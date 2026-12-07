namespace AcikDava.HukukMcp;

internal static class LegislativeQuery
{
    internal static bool Supports(string source) =>
        source is GazetteArchiveClient.Source or "tbmm-teklif" or "tbmm-gerekce" or "tbmm-tutanak" or LegislativeSources.Committee;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        var gazette = source == GazetteArchiveClient.Source;
        var minutes = source == "tbmm-tutanak";
        var committee = source == LegislativeSources.Committee;
        var rationale = source == "tbmm-gerekce";
        var supportsSupplement = gazette || source == CivicPublicationSearchClient.Ysk;
        if ((!supportsSupplement && filters.Supplement.HasValue) ||
            (!gazette && filters.IssueNumber.HasValue && source != PaymentLegislationClient.Source) ||
            (!minutes && !committee && filters.Period.HasValue) || (!rationale && filters.RationaleText is not null))
        {
            throw new ResearchFailure("unsupported-filter", "Bu filtre seçilen kaynağa ait değil.");
        }
        if (!Supports(source))
        {
            return;
        }
        if (new[] { filters.Court, filters.EsasNo, filters.KararNo, filters.Kind, filters.Language, filters.EffectiveOn }
            .Any(value => !string.IsNullOrEmpty(value)) ||
            (gazette || rationale) && (page != 1 || filters.From is not null || filters.To is not null))
        {
            throw new ResearchFailure("unsupported-filter", "Bu yasama kaynağı seçili filtreyi veya sayfayı desteklemiyor.");
        }
        if (gazette)
            ValidateGazetteIssue(query, filters);
        if (rationale)
            ValidateRationaleQuery(query, filters.RationaleText);
        if (minutes && filters.Period is < 1 or > 99)
            throw new ResearchFailure("invalid-query", "Yasama dönemi 1–99 arasında olmalıdır.");
        if (committee)
            CommitteeReports.Validate(query, filters.Period);
    }

    private static void ValidateGazetteIssue(string query, SearchFilters filters)
    {
        var byDate = SearchRequest.TryDate(query, out var date) && date >= new DateOnly(1921, 2, 7);
        var byNumber = GazetteArchiveClient.TryIssue(query, out _) && !filters.IssueNumber.HasValue && filters.Supplement is null or 0;
        if ((!byDate && !byNumber) || filters.IssueNumber is < 1 or > 999999 ||
            filters.Supplement is < 0 or > GazetteArchiveClient.MaximumSupplement)
            throw new ResearchFailure("invalid-query", "Resmî Gazete için yayım tarihi veya arşiv sayısı girin. Mükerrer için yayım tarihi gerekir.");
    }

    private static void ValidateRationaleQuery(string query, string? rationaleText)
    {
        if (!Guid.TryParseExact(query, "D", out _) ||
            rationaleText is not null && !SearchRequest.IsPublicQuery(rationaleText))
            throw new ResearchFailure("invalid-query", "Gerekçe için teklif sonucundaki UUID ve isteğe bağlı kamu arama ifadesini girin.");
    }
}
