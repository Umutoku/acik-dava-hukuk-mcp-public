using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class EcliFiSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new EcliFiSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "ecli-fi";
    private const string Scope = "finnish-finlex-precedent-metadata";
    private const string MediaType = "text/html";
    private const string CasePath = "/fi/oikeuskaytanto/";
    private const string Precedents = "/ennakkopaatokset/";
    private const string SupremeCourt = "KKO";
    private const string SupremeAdministrativeCourt = "KHO";
    private const int FirstPublishedYear = 1926;
    private const int MaximumPageBytes = 2 * 1024 * 1024;

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        ParseIdentifier(query);
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EcliFiFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var id = ParseIdentifier(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, Address(id));
        message.Headers.Accept.ParseAdd(MediaType);
        var bytes = await transport.Fetch(message, MaximumPageBytes, MediaType, cancellation, authorize);
        cancellation.ThrowIfCancellationRequested();
        var decision = Parse(bytes, id, clock.GetUtcNow());
        return new([decision], 1, 1, SearchScope: Scope, HasMore: false);
    }

    internal static Uri Address(string query) => Address(ParseIdentifier(query));

    internal static SearchDocument Parse(byte[] bytes, string query, DateTimeOffset observedAt) =>
        Parse(bytes, ParseIdentifier(query), observedAt);

    private static SearchDocument Parse(byte[] bytes, Identifier id, DateTimeOffset observedAt)
    {
        var canonical = Address(id).AbsoluteUri;
        var document = FinlexEcliPage.Read(bytes, canonical, id.Ecli, id.Citation, id.Year);
        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-finlex-precedent-html",
            ["ecli"] = id.Ecli,
            ["country"] = "FI",
            ["courtCode"] = id.CourtCode,
            ["citation"] = id.Citation,
            ["publicationStatus"] = "metadata-only",
            ["publisher"] = "Finlex",
            ["language"] = "fi"
        };
        if (document.LedgerNumber is not null)
            details["ledgerNumber"] = document.LedgerNumber;

        var court = id.CourtCode == SupremeCourt ? "Korkein oikeus" : "Korkein hallinto-oikeus";
        return new($"{Source}:{id.Ecli}", Source, $"{id.Citation} · {court}", canonical, court,
            string.Empty, id.Ecli, document.DecisionDate, observedAt,
            Sha256: Convert.ToHexStringLower(SHA256.HashData(bytes))) { Details = details };
    }

    private static Uri Address(Identifier id)
    {
        var court = id.CourtCode == SupremeCourt ? "korkein-oikeus" : "korkein-hallinto-oikeus";
        return new(FormattableString.Invariant($"https://{OfficialBudgetHosts.FinlexPublic}{CasePath}{court}{Precedents}{id.Year:D4}/{id.Number}"));
    }

    private static Identifier ParseIdentifier(string query)
    {
        var match = Pattern().Match(query);
        if (!match.Success || !query.All(char.IsAscii) ||
            !int.TryParse(match.Groups[2].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var year) ||
            year < FirstPublishedYear)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliFiQuery));

        return new(query.ToUpperInvariant(), match.Groups[1].Value.ToUpperInvariant(), year,
            int.Parse(match.Groups[3].ValueSpan, CultureInfo.InvariantCulture));
    }

    private readonly record struct Identifier(string Ecli, string CourtCode, int Year, int Number)
    {
        internal string Citation => FormattableString.Invariant($"{CourtCode}:{Year:D4}:{Number}");
    }

    [GeneratedRegex("\\AECLI:FI:(" + SupremeCourt + "|" + SupremeAdministrativeCourt + "):([0-9]{4}):([1-9][0-9]{0,3})\\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();
}
