using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record HistoryCatalog(DateOnly ReviewedThrough, Enactment Original, Provision[] Provisions)
{
    private const string CatalogResource = "StatuteHistories";
    private static readonly Lazy<HistoryCatalog> Catalog = new(LoadCatalog);

    internal static HistorySelection Select(SearchRequest request)
    {
        var query = LawQuery.Parse(request.Query);
        var catalog = Catalog.Value;
        var provision = catalog.Original.Law == query.Number
            ? catalog.Provisions.SingleOrDefault(item => item.Article == query.Article)
            : null;
        if (provision is null)
            throw new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.UnknownHistory));
        var reviewedThrough = provision.ReviewedThrough ?? catalog.ReviewedThrough;
        var chain = request.Source == LegislativeSources.Chain;
        SearchRequest.TryDate(request.Filters.EffectiveOn, out var date);
        if (!chain && (date < catalog.Original.EffectiveFrom || date > reviewedThrough))
            throw new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.UncoveredDate));

        return new(catalog.Original, provision, reviewedThrough, chain, date);
    }

    private static HistoryCatalog LoadCatalog()
    {
        using var stream = typeof(HistoryCatalog).Assembly.GetManifestResourceStream(CatalogResource)
            ?? throw new InvalidOperationException(CatalogResource);
        return JsonSerializer.Deserialize<HistoryCatalog>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException(CatalogResource);
    }
}

internal sealed record HistorySelection(Enactment Original, Provision Provision, DateOnly ReviewedThrough, bool Chain, DateOnly Date)
{
    internal string OriginalTextUrl => Chain ? Original.GazetteUrl : Original.TextUrl;
}

internal sealed record Provision(string Article, string Paragraph, string Title, string Start, string End, string Replace,
        string With, Enactment Amendment, string? Transition, DateOnly? ReviewedThrough, DateOnly? EvidenceObservedOn);

internal sealed record Enactment(string Law, DateOnly AcceptedOn, DateOnly PublishedOn, DateOnly EffectiveFrom, string GazetteIssue,
        string GazetteUrl, string TextUrl, string EffectiveArticle, string EffectiveMarker, string? ChangeArticle,
        string[]? ChangeMarkers, string? TransitionMarker);
