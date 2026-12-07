using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AcikDava.HukukMcp;

internal sealed class EuDecisionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new EuDecisionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string CompetitionSource = "eu-competition";
    internal const string EdpbSource = "edpb-register";
    internal const string LinkedDocument = "official-index-linked-document";
    private const int MaxIndexBytes = 1024 * 1024;
    private const string Html = "text/html";

    internal static bool Supports(string source) => source is CompetitionSource or EdpbSource;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source)) return;
        if (filters != new SearchFilters(From: filters.From, To: filters.To) || page is < 1 or > 10)
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EuDecisionFilters));
        if (query.Length is < 3 or > 120)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EuDecisionQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var address = request.Source == CompetitionSource
            ? EuCompetitionCartelArchive.Index
            : EdpbNationalDecisionRegister.PageAddress(request.Page);
        using var message = new HttpRequestMessage(HttpMethod.Get, address);
        message.Headers.Accept.ParseAdd(Html);
        var bytes = await transport.Fetch(message, MaxIndexBytes, Html, cancellation, authorize);
        var retrievedAt = clock.GetUtcNow();
        return request.Source == CompetitionSource
            ? EuCompetitionCartelArchive.Parse(request, bytes, retrievedAt)
            : EdpbNationalDecisionRegister.Parse(request, bytes, retrievedAt);
    }

    internal static string Value(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";

    internal static bool InRange(DateOnly? date, SearchFilters filters)
    {
        var iso = Value(date);
        return (filters.From is null || iso.Length != 0 && string.CompareOrdinal(iso, filters.From) >= 0) &&
            (filters.To is null || iso.Length != 0 && string.CompareOrdinal(iso, filters.To) <= 0);
    }

    internal static string DocumentKey(Uri address) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(address.AbsoluteUri)))[..24].ToLowerInvariant();

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.EuDecisionResponse));

    internal static string ScopeNote => ResearchMessages.Get(ResearchMessages.EuDecisionScope);
}
