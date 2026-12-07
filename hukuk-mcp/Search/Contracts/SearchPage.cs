namespace AcikDava.HukukMcp;

internal sealed record SearchPage(
    IReadOnlyList<SearchDocument> Documents, int Total, int PageSize, StatuteArticle? Article = null,
    string SearchScope = "official-decisions", bool TotalKnown = true, bool? HasMore = null, string? IncompleteReason = null);
