using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class FinlexPrivacyDecisionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new FinlexPrivacyDecisionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "finlex-privacy-decision";
    private const string DecisionType = "data-protection-ombudsman-decision";
    private const string Authority = "Tietosuojavaltuutettu";

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!Identifier().IsMatch(query))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.FinlexPrivacyQuery));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.FinlexPrivacyFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var bytes = await FinlexAkn.Fetch(transport, WorkPath(request.Query), authorize, cancellation);
        return new([Parse(bytes, request.Query, clock.GetUtcNow())], 1, 1,
            SearchScope: "finlex-data-protection-decision-metadata", HasMore: false);
    }

    internal static Uri Address(string query) => FinlexAkn.Address(WorkPath(query));

    internal static SearchDocument Parse(byte[] bytes, string query, DateTimeOffset observedAt)
    {
        var (document, xml) = FinlexAkn.Read(bytes, "judgment", Changed);
        var number = query[(query.IndexOf('/') + 1)..];
        var (work, expression) = FinlexAkn.Identity(document, WorkPath(query), number, DecisionType, Changed);
        var date = FinlexAkn.Date(work, "dateIssued", Changed);
        if (FinlexAkn.Date(expression, "dateIssued", Changed) != date ||
            !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw Changed();

        var aliases = work.Elements(FinlexAkn.Namespace + "FRBRalias").Where(element => (string?)element.Attribute("name") == "diaryNumber")
            .Take(2).ToArray();
        var docket = aliases is [var alias] ? (string?)alias.Attribute("value") : null;
        if (docket is null || !DocketIdentifier().IsMatch(docket))
            throw Changed();

        return new($"{Source}:{query}", Source, $"{Authority} · {docket}", Address(query).AbsoluteUri,
            Authority, docket, query, date, observedAt, Sha256: Convert.ToHexStringLower(SHA256.HashData(xml)))
        {
            Details = new Dictionary<string, string>
            {
                ["proof"] = "official-finlex-decision-akoma-ntoso",
                ["publisher"] = "Finlex",
                ["language"] = "fin",
                ["publicationStatus"] = "metadata-only",
                ["license"] = "CC BY 4.0",
                ["decisionType"] = DecisionType
            }
        };
    }

    private static string WorkPath(string query) => $"/akn/fi/judgment/{DecisionType}/{query}";

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.FinlexPrivacyResponse));

    [GeneratedRegex(@"\A20[0-9]{2}/[1-9][0-9]{0,8}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\A(?:[A-Z]{2,5}/)?[1-9][0-9]{0,8}/(?:[1-9][0-9]{0,5}/)?20[0-9]{2}\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocketIdentifier();
}
