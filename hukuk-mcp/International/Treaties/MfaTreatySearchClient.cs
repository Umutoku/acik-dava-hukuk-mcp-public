namespace AcikDava.HukukMcp;

internal sealed class MfaTreatySearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new MfaTreatySearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "mfa-treaties";
    private const string Scope = "turkish-mfa-treaties";
    private const string MediaType = "text/html";
    private const int MaxPageBytes = 2 * 1024 * 1024;
    private const int ResultLimit = 10;
    private static readonly Uri Home = new($"https://{OfficialBudgetHosts.ForeignMinistryTreatyDatabase}/");

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (query.Length is < 1 or > 100 || !SearchRequest.IsPublicQuery(query) ||
            (!MfaTreatyPages.IsRecordId(query) && (query.Length < 3 || !query.Any(char.IsLetter))))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.MfaTreatyQuery));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.MfaTreatyFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        Validate(input.Source, input.Query, input.Page, input.Filters);
        if (MfaTreatyPages.IsRecordId(input.Query))
        {
            using var get = Request(HttpMethod.Get, MfaTreatyPages.RecordAddress(input.Query));
            var detail = await transport.Fetch(get, MaxPageBytes, MediaType, cancellation, authorize);
            return new([MfaTreatyPages.ParseRecord(detail, input.Query, clock.GetUtcNow())], 1, 1,
                SearchScope: Scope, HasMore: false);
        }

        using var form = Request(HttpMethod.Get, Home);
        var html = await transport.Fetch(form, MaxPageBytes, MediaType, cancellation, authorize);
        using var submit = Request(HttpMethod.Post, Home);
        submit.Content = new FormUrlEncodedContent(MfaTreatyPages.SearchFields(html, input.Query));
        submit.Headers.Referrer = Home;
        var result = await RequestBudget.RunAfterSpacing(
            () => transport.Fetch(submit, MaxPageBytes, MediaType, cancellation, authorize), clock, cancellation);
        var records = MfaTreatyPages.ParseSearch(result, input.Query, clock.GetUtcNow(), ResultLimit);
        return new(records.Documents, records.ObservedCount, ResultLimit, SearchScope: Scope,
            TotalKnown: !records.HasPublisherPaging, HasMore: false, IncompleteReason:
            records.ObservedCount > ResultLimit || records.HasPublisherPaging
                ? ResearchMessages.Get(ResearchMessages.MfaTreatySearchLimit) : null);
    }

    private static HttpRequestMessage Request(HttpMethod method, Uri address)
    {
        var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.ParseAdd(MediaType);
        return request;
    }
}
