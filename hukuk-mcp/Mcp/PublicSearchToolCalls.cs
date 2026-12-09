using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static AcikDava.HukukMcp.McpToolProtocol;
using static AcikDava.HukukMcp.PublicCatalogServer;

namespace AcikDava.HukukMcp;

internal sealed class PublicSearchToolCalls(PublicSearch? search, OfficialSourceGuidance guidance, bool interactivePublicApproval = false)
{
    private readonly PublicSearchBatch batchSearch = new(search, TimeProvider.System, guidance);
    private readonly InteractiveSearchApproval? approval = interactivePublicApproval && search is not null ? new(search, guidance) : null;

    internal static bool Handles(string? name) => name is SearchTool or SearchBatchInput.BatchTool or SearchBatchInput.RefineTool;

    internal async ValueTask<CallToolResult> Run(string name, JsonElement arguments, Action<OfficialSource?> selectSource,
        CancellationToken cancellation, McpServer? interactiveServer = null)
    {
        if (name == SearchBatchInput.RefineTool)
        {
            var preview = SearchRefinement.Preview(SearchBatchInput.Parse(arguments, refine: true, guidance), guidance);
            return StructuredSuccess(preview);
        }

        if (name == SearchBatchInput.BatchTool)
        {
            var batch = SearchBatchInput.Parse(arguments, refine: false, guidance);
            if (approval is not null && await approval.Declined(interactiveServer, batch.ApprovedPages(), cancellation))
                return ApprovalDeclined();
            return search is null && !batch.Searches.Any(guidance.IsManualSearch)
                ? ApprovalRequired()
                : StructuredSuccess(await batchSearch.Run(batch, cancellation));
        }

        var source = guidance.Find(arguments);
        selectSource(source);
        var browserOnly = guidance.IsManualSearch(arguments);
        var request = SearchRequest.Parse(arguments, browserOnly);
        if (browserOnly)
        {
            return Error(OfficialSourceGuidance.ManualCode,
                ResearchMessages.Get(ResearchMessages.PublicSourceBrowserOnly),
                guidance: OfficialSourceGuidance.ForFailure(source, OfficialSourceGuidance.ManualCode, request.Query));
        }
        if (approval is not null && await approval.Declined(interactiveServer, [request], cancellation))
            return ApprovalDeclined();
        if (search is null)
            return ApprovalRequired();
        var result = await search.Run(request, cancellation);
        return StructuredSuccess(result with { CitationVerifyArguments = PublicCitationVerifier.StatuteArguments(request, result) });
    }

    private static CallToolResult ApprovalRequired() =>
        Error(SearchBatchInput.NeedsReview, ResearchMessages.Get(ResearchMessages.PublicSearchApproval));

    private static CallToolResult ApprovalDeclined() =>
        Error(InteractiveSearchApproval.DeclinedCode, ResearchMessages.Get(ResearchMessages.InteractiveSearchApprovalDeclined));
}
