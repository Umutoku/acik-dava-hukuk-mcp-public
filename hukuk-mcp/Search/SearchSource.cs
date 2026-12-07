namespace AcikDava.HukukMcp;

internal delegate Task<SearchPage> SearchOperation(
    SearchDependencies dependencies, SearchRequest request, Action authorize, CancellationToken cancellation);

internal delegate void SearchValidation(string source, string query, int page, SearchFilters filters);

internal sealed record SearchSource(
    Func<string, bool> Supports,
    SearchOperation? Execute = null,
    SearchValidation? Validate = null,
    Func<SearchRequest, SearchCacheFilters>? Cache = null,
    bool ValidateSharedFilters = false,
    Func<string, string?, bool>? AcceptStructuredQuery = null,
    bool AppliesEffectiveDate = false,
    bool AcceptsLawNumber = false);

internal readonly record struct SearchDependencies(
    OfficialTransport Transport, TimeProvider Clock, CompetitionOpenDataset? Competition, string? KnownPdf);

internal readonly record struct SearchCacheFilters(string? EsasNo = null, string? KararNo = null, SearchFilters? Upstream = null)
{
    internal static SearchCacheFilters All(SearchRequest request) => new(Upstream: request.Filters);
}
