namespace AcikDava.HukukMcp;

internal readonly record struct SearchCacheKey(
    string Source, string Query, int Page, string SearchIn, string LegislationType, string? EsasNo, string? KararNo,
    SearchFilters? UpstreamFilters)
{
    internal static SearchCacheKey From(SearchRequest request)
    {
        var scope = SearchSources.Find(request.Source)?.Cache?.Invoke(request) ?? default;
        var upstream = request.Filters.LawNumber is not null ? request.Filters : scope.Upstream;
        return new(request.Source, request.Query, request.Page, request.SearchIn, request.LegislationType,
            scope.EsasNo, scope.KararNo, upstream);
    }
}
