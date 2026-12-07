namespace AcikDava.HukukMcp;

internal sealed class HudocExecutionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new HudocExecutionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "hudoc-exec";
    private const string Scope = "echr-execution-case";
    private const string Publisher = "Council of Europe";
    private const string Json = "application/json";
    private const int MaxResponseBytes = 128 * 1024;
    private const int PageSize = 1;

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!HudocExecutionRecords.IsApplicationNumber(query))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.HudocExecutionQuery));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.HudocExecutionFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        using var caseRequest = new HttpRequestMessage(HttpMethod.Get, HudocExecutionRecords.CaseSearch(request.Query));
        var caseBytes = await transport.Fetch(caseRequest, MaxResponseBytes, Json, cancellation, authorize);
        var execution = HudocExecutionRecords.Case(caseBytes, request.Query);
        if (execution is null)
            return new([], 0, PageSize, SearchScope: Scope, HasMore: false);

        var details = new Dictionary<string, string>
        {
            ["documentKind"] = Scope,
            ["proof"] = "official-execution-record",
            ["applicationNumber"] = request.Query,
            ["executionStatus"] = execution.Status,
            ["respondentState"] = execution.State
        };
        if (execution.Supervision is { } supervision)
            details["supervisionProcedure"] = supervision;
        if (execution.FinalJudgmentDate is { } final)
            details["finalJudgmentDate"] = final;

        string? incomplete = null;
        try
        {
            var committee = await VerifyCommittee(caseRequest.RequestUri!, request.Query, execution.State, cancellation);
            details["committeeDocumentStatus"] = committee is null ? "not-indexed" : "verified";
            if (committee is not null)
            {
                details["committeeDocumentReference"] = committee.Reference;
                details["committeeDocumentDate"] = committee.Date;
                details["committeeDocumentUrl"] = HudocExecutionRecords.RecordAddress(committee.Id).AbsoluteUri;
                details["committeeDocumentVerified"] = "true";
            }
        }
        catch (ResearchFailure error)
        {
            details["committeeDocumentStatus"] = "unverified";
            details["committeeVerificationError"] = error.Code;
            if (error.RetryAt is { } retryAt)
                details["committeeRetryAt"] = retryAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
            incomplete = error.Message;
        }

        var document = new SearchDocument(
            $"{Source}:{execution.Id}", Source, execution.Title, HudocExecutionRecords.RecordAddress(execution.Id).AbsoluteUri,
            Publisher, "", request.Query, execution.JudgmentDate, clock.GetUtcNow()) { Details = details };
        return new([document], 1, PageSize, SearchScope: Scope, HasMore: false, IncompleteReason: incomplete);
    }

    private async Task<HudocExecutionRecords.CommitteeRecord?> VerifyCommittee(
        Uri previous, string application, string state, CancellationToken cancellation)
    {
        using var relatedRequest = new HttpRequestMessage(HttpMethod.Get, HudocExecutionRecords.CommitteeSearch(application));
        var related = await transport.FetchFollowing(previous, relatedRequest, MaxResponseBytes, Json, cancellation);
        var indexed = HudocExecutionRecords.Committee(related, application, state);
        if (indexed is null)
            return null;

        using var documentRequest = new HttpRequestMessage(HttpMethod.Get, HudocExecutionRecords.CommitteeItem(indexed.Id));
        var document = await transport.FetchFollowing(relatedRequest.RequestUri!, documentRequest, MaxResponseBytes, Json, cancellation);
        var confirmed = HudocExecutionRecords.Committee(document, application, state, indexed.Id);
        if (indexed != confirmed)
            throw HudocExecutionRecords.Changed();
        return indexed;
    }
}
