namespace AcikDava.HukukMcp;

internal sealed record PublicSearchResult(
    string Status, string Message, IReadOnlyList<SearchDocument> Sources, string SearchScope,
    StatuteArticle? Article, int? Total, bool HasMore, bool Cached, DateTimeOffset RetrievedAt,
    SearchFilterSummary? Filter, bool Stale = false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public System.Text.Json.JsonElement? NextSearchArguments { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public System.Text.Json.JsonElement? CitationVerifyArguments { get; init; }
}

internal sealed record SearchFilterSummary(string Scope, SearchFilters Criteria, int Scanned, int Matched, int? UpstreamTotal);
