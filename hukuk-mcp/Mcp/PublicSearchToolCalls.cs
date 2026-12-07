using System.Text.Json;
using ModelContextProtocol.Protocol;
using static AcikDava.HukukMcp.McpToolProtocol;
using static AcikDava.HukukMcp.PublicCatalogServer;

namespace AcikDava.HukukMcp;

internal sealed class PublicSearchToolCalls(PublicSearch? search, OfficialSourceGuidance guidance)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly PublicSearchBatch batchSearch = new(search, TimeProvider.System, guidance);

    internal static bool Handles(string? name) => name is SearchTool or SearchBatchInput.BatchTool or SearchBatchInput.RefineTool;

    internal async ValueTask<CallToolResult> Run(string name, JsonElement arguments, Action<OfficialSource?> selectSource,
        CancellationToken cancellation)
    {
        if (name == SearchBatchInput.RefineTool)
        {
            var preview = SearchRefinement.Preview(SearchBatchInput.Parse(arguments, refine: true, guidance));
            return Success(JsonSerializer.Serialize(preview, Json));
        }

        if (name == SearchBatchInput.BatchTool)
        {
            var batch = SearchBatchInput.Parse(arguments, refine: false, guidance);
            return search is null && !batch.Searches.Any(guidance.IsManualSearch)
                ? ApprovalRequired()
                : Success(JsonSerializer.Serialize(await batchSearch.Run(batch, cancellation), Json));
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
        return search is null ? ApprovalRequired() :
            Success(JsonSerializer.Serialize(await search.Run(request, cancellation), Json));
    }

    private static CallToolResult ApprovalRequired() =>
        Error(SearchBatchInput.NeedsReview, ResearchMessages.Get(ResearchMessages.PublicSearchApproval));
}
