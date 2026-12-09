namespace AcikDava.HukukMcp;

internal sealed class InstitutionBulletinClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        BulletinSources.Supports,
        static (services, request, authorize, cancellation) =>
            new InstitutionBulletinClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        BulletinQuery.Validate,
        Cache: SearchCacheFilters.All,
        ValidateSharedFilters: true);

    private const int MaximumIndexBytes = 1024 * 1024;
    private const int MaximumPdfBytes = 32 * 1024 * 1024;

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        var directory = BulletinSources.Directory(input);
        using var directoryRequest = new HttpRequestMessage(HttpMethod.Get, directory);
        var html = await transport.Fetch(directoryRequest, MaximumIndexBytes, BulletinSources.Html, token, authorize);
        var index = BulletinIndex.Read(html, directory, input);
        if (index.Issue is not { } selected)
            return new SearchPage([], 0, 1, SearchScope: input.Source, TotalKnown: !index.HasMore, HasMore: index.HasMore);

        using var download = new HttpRequestMessage(HttpMethod.Get, selected.Address);
        var bytes = await transport.FetchFollowing(directory, download, MaximumPdfBytes, BulletinSources.Pdf, token);
        return BulletinPdfEvidence.Read(bytes, selected, directory, input, clock, token);
    }
}
