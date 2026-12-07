using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed partial class EcliItGazetteSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) => IsGazetteQuery(request.Query)
            ? new EcliItGazetteSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation)
            : new EcliItCourtRdfSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "ecli-it";
    private const string Scope = "italian-constitutional-gazette-metadata";
    private const string Court = "Corte costituzionale";
    private const string MediaType = "text/html";
    private const string IsoDate = "yyyy-MM-dd";
    private const int MaxHtmlBytes = 512 * 1024;
    private const int FirstSupportedYear = 2000;
    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");
    private static readonly Uri Host = new($"https://{OfficialBudgetHosts.ItalianGazette}/");

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (IsGazetteQuery(query))
            ParseIdentifier(query);
        else
            ItalianEcliIdentity.Parse(query);
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EcliItGazetteFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var identifier = ParseIdentifier(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, Address(identifier));
        message.Headers.Accept.ParseAdd(MediaType);
        var bytes = await transport.Fetch(message, MaxHtmlBytes, MediaType, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var result = Parse(bytes, identifier, clock.GetUtcNow());
        return new([result], 1, 1, SearchScope: Scope, HasMore: false);
    }

    internal static Uri Address(string query) => Address(ParseIdentifier(query));

    internal static bool IsGazetteQuery(string query) => query.Contains('|');

    private static Uri Address(Identifier id) => new(Host,
        FormattableString.Invariant($"eli/id/{id.PublishedOn:yyyy/MM/dd}/{id.PublisherCode}/s1"));

    internal static SearchDocument Parse(byte[] bytes, string query, DateTimeOffset observedAt) =>
        Parse(bytes, ParseIdentifier(query), observedAt);

    private static SearchDocument Parse(byte[] bytes, Identifier id, DateTimeOffset observedAt)
    {
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        var headings = document.QuerySelectorAll("#testa_atto > h2.consultazione");
        var descriptions = document.QuerySelectorAll("#testa_atto > h3.consultazione");
        var links = document.QuerySelectorAll("#testa_atto .link_gazzetta a[href]");
        if (headings.Length != 1 || descriptions.Length != 1 || links.Length != 1)
            throw Changed();

        var header = DecisionHeading().Match(RegulatorPublicationMarkup.Compact(headings[0].TextContent));
        if (!header.Success || ParseNumber(header.Groups["number"].Value) != id.Number ||
            !DecisionDates(header.Groups["dates"].Value, out var decided, out var filed) ||
            filed.Year != id.Year || filed > id.PublishedOn)
            throw Changed();

        var printedCodes = PrintedPublisherCode().Matches(descriptions[0].TextContent);
        if (printedCodes.Count != 1 || printedCodes[0].Groups["code"].Value != id.PublisherCode)
            throw Changed();

        var label = PublicationHeading().Match(RegulatorPublicationMarkup.Compact(links[0].TextContent));
        var issue = label.Success ? ParseNumber(label.Groups["issue"].Value) : 0;
        if (issue == 0 || !DateOnly.TryParseExact(label.Groups["date"].Value, "d-M-yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var published) || published != id.PublishedOn ||
            !Uri.TryCreate(Host, links[0].GetAttribute("href"), out var pdf) || pdf.AbsoluteUri != GazettePdf(published, issue))
            throw Changed();

        var kind = header.Groups["kind"].Value;
        var judgment = FormattableString.Invariant($"{id.Number}/{id.Year:D4}");
        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-italy-constitutional-gazette",
            ["ecli"] = id.Ecli,
            ["country"] = "IT",
            ["courtCode"] = "COST",
            ["judgmentNumber"] = judgment,
            ["documentType"] = kind,
            ["filedOn"] = filed.ToString(IsoDate, CultureInfo.InvariantCulture),
            ["gazettePublishedOn"] = published.ToString(IsoDate, CultureInfo.InvariantCulture),
            ["gazetteIssue"] = issue.ToString(CultureInfo.InvariantCulture),
            ["gazetteCode"] = id.PublisherCode,
            ["gazettePdfUrl"] = pdf.AbsoluteUri,
            ["language"] = "it",
            ["publicationStatus"] = "metadata-only"
        };
        return new($"{Source}:{id.Ecli}", Source, $"{Court} · {kind} {judgment}", Address(id).AbsoluteUri, Court, "",
            id.Ecli, decided.ToString(IsoDate, CultureInfo.InvariantCulture), observedAt,
            Sha256: Convert.ToHexStringLower(SHA256.HashData(bytes))) { Details = details };
    }

    private static string GazettePdf(DateOnly published, int issue) =>
        FormattableString.Invariant($"{Host}eli/gu/{published:yyyy/MM/dd}/{issue}/s1/pdf");

    private static bool DecisionDates(string value, out DateOnly decided, out DateOnly filed)
    {
        decided = filed = default;
        var dates = value.Split('-', StringSplitOptions.TrimEntries);
        if (dates is not [var first, var second] ||
            !DateOnly.TryParseExact(second, "d MMMM yyyy", Italian, DateTimeStyles.None, out filed))
            return false;
        if (IntegerPattern().IsMatch(first))
            first += " " + filed.ToString("MMMM", Italian);
        if (!YearAtEnd().IsMatch(first))
            first += " " + filed.Year.ToString(CultureInfo.InvariantCulture);
        return DateOnly.TryParseExact(first, "d MMMM yyyy", Italian, DateTimeStyles.None, out decided) && decided <= filed;
    }

    private static int ParseNumber(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static Identifier ParseIdentifier(string query)
    {
        var pieces = query.Split('|', StringSplitOptions.TrimEntries);
        if (pieces is not [var ecli, var release, var code] ||
            !PublisherCode().IsMatch(code) || !DateOnly.TryParseExact(release, IsoDate, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var published))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliItGazetteQuery));

        var identity = ItalianEcliIdentity.Parse(ecli);
        if (identity.Year < FirstSupportedYear || published.Year < identity.Year || published.Year > identity.Year + 1)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliItGazetteQuery));
        return new(identity.Value, identity.Year, identity.Number, published, code);
    }

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.EcliItGazetteResponse));

    [GeneratedRegex(@"\AT-[0-9]{6}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PublisherCode();

    [GeneratedRegex(@"\((?<code>T-[0-9]{6})\)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PrintedPublisherCode();

    [GeneratedRegex(@"\AN\. (?<number>[1-9][0-9]{0,3}) (?<kind>SENTENZA|ORDINANZA) (?<dates>[0-9\p{L} -]{5,64})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionHeading();

    [GeneratedRegex(@"\A\(GU 1a Serie Speciale - Corte Costituzionale n\.\s*(?<issue>[1-9][0-9]{0,2}) del (?<date>[0-9]{1,2}-[0-9]{1,2}-[0-9]{4})\)\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PublicationHeading();

    [GeneratedRegex(@"\A[0-9]{1,2}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IntegerPattern();

    [GeneratedRegex(@" [0-9]{4}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex YearAtEnd();

    private sealed record Identifier(string Ecli, int Year, int Number, DateOnly PublishedOn, string PublisherCode);
}
