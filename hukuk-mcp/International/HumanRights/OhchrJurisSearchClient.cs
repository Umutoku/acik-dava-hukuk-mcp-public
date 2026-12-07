namespace AcikDava.HukukMcp;

internal sealed class OhchrJurisSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new OhchrJurisSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "ohchr-juris";
    private const string Scope = "ohchr-jurisprudence-record";
    private const string Html = "text/html";
    private const int MaximumBytes = 256 * 1024;

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.OhchrJurisFilters));
        OhchrJurisRecords.Locator.Parse(query);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var locator = OhchrJurisRecords.Locator.Parse(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, locator.Address);
        var bytes = await transport.Fetch(message, MaximumBytes, Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var document = OhchrJurisRecords.Read(bytes, locator, clock.GetUtcNow());
        return new([document], 1, 1, SearchScope: Scope, HasMore: false);
    }
}
