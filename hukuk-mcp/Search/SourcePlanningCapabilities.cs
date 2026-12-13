namespace AcikDava.HukukMcp;

internal sealed record SourcePlanningCapabilities(string QueryMode, PlanningDateFilters DateFilters,
    PlanningPagination Pagination, PlanningEvidence Evidence, bool RequiresLocalApproval)
{
    internal const string SearchMode = "search";
    internal const string IdentifierMode = "identifier";
    internal const string BrowserMode = "browser";
    internal const string LocalDocumentMode = "local-document";
    internal const string DateRangeUnavailable = "Bu rota istenen tarih aralığıyla otomatik arama sunmuyor.";
    internal const string EffectiveDateDoesNotMatch = "Tarihsel sürüm için kanun numarasını ve maddeyi girin.";

    private static readonly PlanningDateFilters NoDates = new("not-supported", []);
    private static readonly PlanningDateFilters ReturnedPages = new("returned-page", ["from", "to"]);
    private static readonly PlanningDateFilters Publisher = new("official-query", ["from", "to"]);
    private static readonly PlanningDateFilters SelectedCatalogue = new("selected-catalog", ["from", "to"]);
    private static readonly PlanningDateFilters Historical = new("effective-date", ["effectiveOn"]);
    private static readonly PlanningPagination NoPaging = new("not-applicable", null);
    private static readonly PlanningPagination InputNeeded = new("requires-query", null);
    private static readonly PlanningPagination FirstPage = new("single-page", 1);
    private static readonly PlanningPagination WithContinuation = new("search-pages", SearchRequest.MaximumPage);

    internal static SourcePlanningCapabilities Describe(OfficialSource source, string mode, SearchRequest? request)
    {
        var localApproval = mode is SearchMode or IdentifierMode or LocalDocumentMode;
        var pagination = Paging(mode, request);
        var queryMode = QueryKind(source.Id, mode, request, pagination);
        var dateFilters = mode is BrowserMode or LocalDocumentMode ? NoDates : DateScope(source.Id, request);
        var readTool = SupportsDecisionRead(source.Id) ? PublicCatalogServer.ReadDocumentTool : null;
        var evidence = new PlanningEvidence(EvidenceLevel(source.Id, mode, request, readTool), source.TextAvailability,
            source.Verification, source.HistoricalCoverage, readTool);
        return new(queryMode, dateFilters, pagination, evidence, localApproval);
    }

    internal static PlanningDateFilters DateScope(string source, SearchRequest? request = null) => source switch
    {
        LegislativeSources.History => Historical,
        GibTaxSearchClient.Source or MarketPublicationSearchClient.SpkPrinciple => SelectedCatalogue,
        LaborStandardsSearchClient.Sgk when request is not null &&
            LaborPublicationQuery.Parse(request.Source, request.Query)?.Directory is false => SelectedCatalogue,
        CourtDecisionSources.CourtOfCassation or CourtDecisionSources.CouncilOfState or
            CourtDecisionSources.UyapPrecedent or "tbmm-teklif" or LegislativeSources.Committee or
            "tbmm-tutanak" or RightsDecisionSearchClient.Kdk => Publisher,
        CourtDecisionSources.AymNorm or CourtDecisionSources.AymIndividual or AgencyDecisionSearchClient.Competition or
            AgencyDecisionSearchClient.Kvkk => ReturnedPages,
        _ when BedestenSource.Supports(source) => ReturnedPages,
        _ => NoDates
    };

    private static string QueryKind(string source, string mode, SearchRequest? request, PlanningPagination pagination)
    {
        if (mode != SearchMode)
            return mode;
        if (request is null)
            return SearchMode;
        return request.LawLocator?.Number is not null ||
            (source is CourtDecisionSources.AymNorm or CourtDecisionSources.AymIndividual &&
                CourtPortalSearchClient.IsCitation(request.Query)) ||
            (AgencyDecisionSearchClient.Supports(source) && pagination == FirstPage)
            ? IdentifierMode
            : "keywords";
    }

    // The next page is accepted only if the exact plan draft passes the normal search validator.
    // More results still depend on the live response and separate page authorization.
    private static PlanningPagination Paging(string mode, SearchRequest? request)
    {
        if (mode is BrowserMode or LocalDocumentMode)
            return NoPaging;
        if (request is null)
            return mode == IdentifierMode ? NoPaging : InputNeeded;
        return SearchBatchInput.NextPageArguments(request).HasValue ? WithContinuation : FirstPage;
    }

    private static string EvidenceLevel(string id, string mode, SearchRequest? request, string? readTool) => mode switch
    {
        BrowserMode => "browser-reference",
        LocalDocumentMode => "local-document-required",
        _ when id == LegislativeSources.History => "history-extract",
        _ when readTool is not null => "metadata-with-decision-read",
        _ when id is "tbmm-gerekce" or GibTaxSearchClient.Source || request?.LawLocator?.Article is not null
            => "official-document-excerpt",
        _ => "metadata"
    };

    private static bool SupportsDecisionRead(string id) => BedestenSource.Supports(id) ||
        id is CourtDecisionSources.CourtOfCassation or CourtDecisionSources.CouncilOfState or
            CourtDecisionSources.UyapPrecedent or CourtDecisionSources.AymNorm or CourtDecisionSources.AymIndividual or
            PortalJudgmentReader.Dispute or PortalJudgmentReader.Sayistay;
}

internal sealed record PlanningDateFilters(string Scope, IReadOnlyList<string> Parameters)
{
    internal bool AllowsRange => Parameters.Contains("from") && Parameters.Contains("to");
}

internal sealed record PlanningPagination(string Mode, int? MaxPage);
internal sealed record PlanningEvidence(string Level, string? TextAvailability, string? Verification, string? HistoricalCoverage, string? ReadTool);
