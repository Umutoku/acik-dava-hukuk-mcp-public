using System.Text.Json;
using ModelContextProtocol.Protocol;
using static AcikDava.HukukMcp.McpToolProtocol;
using static AcikDava.HukukMcp.PublicCatalogServer;

namespace AcikDava.HukukMcp;

internal sealed class PublicDocumentToolCalls(
    PublicDecisionReader? reader, InstitutionReader? institutions, OfficialSourceGuidance guidance)
{
    internal static bool Handles(string? name) => name == ReadDocumentTool || InstitutionRequest.IsTool(name);

    internal async ValueTask<CallToolResult> Run(string name, JsonElement arguments, Action<OfficialSource?> selectSource,
        CancellationToken cancellation)
    {
        if (name == ReadDocumentTool)
        {
            var request = DecisionReadRequest.Parse(arguments);
            selectSource(guidance.FindById(DecisionReadRequest.SourceOf(request.Id)!));
            return reader is null
                ? Error("needs-review", "Canlı kamu metni için yerel onay gerekli.")
                : StructuredSuccess(await reader.Run(request, cancellation));
        }

        var official = InstitutionRequest.Parse(name, arguments);
        selectSource(guidance.FindById(official.Source));
        return institutions is null
            ? Error("needs-review", "Bu resmî belge kimliği için yerel onay gerekli.")
            : StructuredSuccess(await institutions.Run(official, cancellation));
    }
}
