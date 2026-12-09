using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class BulletinQuery
{
    private const string InvalidQuery = "invalid-query";
    private const string UnsupportedFilter = "unsupported-filter";

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        var supported = BulletinSources.Supports(source);
        if (!supported)
        {
            if (filters.BulletinText is not null || filters.BulletinSeries is not null)
                throw new ResearchFailure(UnsupportedFilter, ResearchMessages.Get(ResearchMessages.InstitutionBulletinFilter));
            return;
        }
        if ((source != BulletinSources.Spk && page != 1) ||
            (source != BulletinSources.Insurance && filters.BulletinSeries is not null) ||
            filters with { BulletinSeries = null, BulletinText = null } != new SearchFilters())
            throw new ResearchFailure(UnsupportedFilter, ResearchMessages.Get(ResearchMessages.InstitutionBulletinFilter));
        if (!(source == BulletinSources.Spk ? IsSpkIssue(query) : Issue().IsMatch(query)) ||
            filters.BulletinSeries is not (null or BulletinSources.Newsletter or BulletinSources.Journal) ||
            filters.BulletinText is not null && (!SearchRequest.IsPublicQuery(filters.BulletinText) ||
                BulletinText.Normalize(filters.BulletinText).Length == 0))
            throw new ResearchFailure(InvalidQuery, ResearchMessages.Get(ResearchMessages.InstitutionBulletinQuery));
    }

    internal static bool IsSpkIssue(string value) => SpkIssue().IsMatch(value);

    [GeneratedRegex(@"\A20[0-9]{2}/[1-9][0-9]{0,3}\z")]
    private static partial Regex SpkIssue();
    [GeneratedRegex(@"\A[1-9][0-9]{0,3}\z")]
    private static partial Regex Issue();
}
