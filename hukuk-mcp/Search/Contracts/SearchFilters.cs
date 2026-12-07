namespace AcikDava.HukukMcp;

internal sealed record SearchFilters(
    string? Court = null, string? EsasNo = null, string? KararNo = null,
    string? From = null, string? To = null, string? Kind = null,
    string? Language = null, string? EffectiveOn = null,
    string? SearchIn = null, string? LegislationType = null, int? IssueNumber = null, int? Supplement = null,
    int? Period = null, string? RationaleText = null, string? LawNumber = null, string? ProcurementType = null, string? Ikn = null,
    string? BulletinText = null, string? BulletinSeries = null,
    string? AuditCategory = null, int? AuditYear = null,
    string? ArticleFrom = null, string? ArticleTo = null, int? Paragraph = null,
    string? Clause = null, string? DocumentText = null)
{
    internal bool Active => new[] { Court, EsasNo, KararNo, From, To, Kind, Language, EffectiveOn }
        .Any(value => !string.IsNullOrEmpty(value));
}
