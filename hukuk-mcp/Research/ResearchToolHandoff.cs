using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed record ResearchToolHandoff(
    string Tool,
    JsonElement Arguments,
    string Coverage,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ApprovalFlag = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? ApprovalArguments = null)
{
    internal static ResearchToolHandoff? ForOfficial(string tool, string source, string identifier, string coverage)
    {
        var approval = OfficialApproval(source, identifier);
        var arguments = tool switch
        {
            InstitutionRequest.ArticleTool => JsonSerializer.SerializeToElement(new { articleId = identifier }),
            InstitutionRequest.EuTool => JsonSerializer.SerializeToElement(new { identifier }),
            _ => approval
        };
        try
        {
            if (InstitutionRequest.Parse(tool, arguments).Source != source)
                return null;
        }
        catch (ResearchFailure)
        {
            return null;
        }
        return new(tool, arguments, coverage, ResearchMcpOptions.OfficialApprovalFlag, approval);
    }

    internal static ResearchToolHandoff ForSearch(SearchRequest request, string coverage)
    {
        var arguments = SearchBatchInput.ToWire(request);
        return new(PublicCatalogServer.SearchTool, arguments, coverage, ResearchMcpOptions.SearchApprovalFlag, arguments);
    }

    internal static ResearchToolHandoff ForDecision(string id) =>
        new(PublicCatalogServer.ReadDocumentTool, JsonSerializer.SerializeToElement(new { id, offset = 0 }),
            "decision-read", DecisionReadRequest.ApprovalFlag, JsonSerializer.SerializeToElement(id));

    internal static JsonElement OfficialApproval(string source, string identifier) =>
        JsonSerializer.SerializeToElement(new { source, identifier });
}
