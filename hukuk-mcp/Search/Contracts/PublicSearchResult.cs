namespace AcikDava.HukukMcp;

internal sealed record PublicSearchResult(
    string Status, string Message, IReadOnlyList<SearchDocument> Sources, string SearchScope,
    StatuteArticle? Article, int? Total, bool HasMore, bool Cached, DateTimeOffset RetrievedAt,
    SearchFilterSummary? Filter, bool Stale = false);

internal sealed record SearchFilterSummary(string Scope, SearchFilters Criteria, int Scanned, int Matched, int? UpstreamTotal);
