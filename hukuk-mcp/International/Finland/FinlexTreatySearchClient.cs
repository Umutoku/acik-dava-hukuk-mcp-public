using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal sealed partial class FinlexTreatySearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new FinlexTreatySearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "finlex-treaty";
    private const string Series = "Sopimussarja";
    private const string DocumentType = "treaty";
    private const string DateFormat = "yyyy-MM-dd";
    private const string WorkPrefix = "/akn/fi/doc/" + DocumentType + "/";
    private const string PublicPath = "/fi/valtiosopimukset/sopimussarja/";

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!Identifier().IsMatch(query))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.FinlexTreatyQuery));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.FinlexTreatyFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var bytes = await FinlexAkn.Fetch(transport, WorkPrefix + request.Query, authorize, cancellation);
        return new([Parse(bytes, request.Query, clock.GetUtcNow())], 1, 1, SearchScope: "finlex-treaty-series-metadata", HasMore: false);
    }

    internal static SearchDocument Parse(byte[] bytes, string query, DateTimeOffset observedAt)
    {
        var path = WorkPrefix + query;
        var (document, xml) = FinlexAkn.Read(bytes, "doc", Changed);
        var number = query[(query.IndexOf('/') + 1)..];
        var year = query[..4];
        var (work, expression) = FinlexAkn.Identity(document, path, number, DocumentType, Changed);
        var preface = FinlexAkn.One(document, "preface", Changed);
        if (ReadText(preface, "docNumber", 32) != $"{number}/{year}")
            throw Changed();
        var title = ReadText(preface, "docTitle", 1000);
        var publicationDate = MatchedDate(work, expression, "datePublished") ?? throw Changed();
        if (!publicationDate.StartsWith(year + "-", StringComparison.Ordinal))
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-finlex-treaty-series-akoma-ntoso",
            ["documentKind"] = "finnish-treaty-series-publication",
            ["language"] = "fin",
            ["publisher"] = "Finlex",
            ["license"] = "CC BY 4.0",
            ["publicationDate"] = publicationDate,
            ["publicationStatus"] = "metadata-only",
            ["metadataUrl"] = FinlexAkn.Address(path).AbsoluteUri
        };
        if (MatchedDate(work, expression, "dateSigned") is { } signed)
            details["documentSignedOn"] = signed;

        var url = $"https://{OfficialBudgetHosts.FinlexPublic}{PublicPath}{query}";
        return new($"{Source}:{query}", Source, title, url, Series, "", query, "", observedAt,
            Sha256: Convert.ToHexStringLower(SHA256.HashData(xml))) { Details = details };
    }

    private static string ReadText(XElement parent, string name, int maximumLength)
    {
        var items = parent.Descendants(FinlexAkn.Namespace + name).Take(2).ToArray();
        var text = items is [var item] ? item.Value.Trim() : "";
        return text.Length > 0 && text.Length <= maximumLength && !text.Any(char.IsControl) ? text : throw Changed();
    }

    private static string? MatchedDate(XElement work, XElement expression, string label)
    {
        var date = FinlexAkn.Date(work, label, Changed);
        if (FinlexAkn.Date(expression, label, Changed) != date ||
            date is not null && !DateOnly.TryParseExact(date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw Changed();
        return date;
    }

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.FinlexTreatyResponse));

    [GeneratedRegex(@"\A(?:1999|20[0-9]{2})/[1-9][0-9]{0,5}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Identifier();
}
