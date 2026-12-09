using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static AcikDava.HukukMcp.McpToolProtocol;
using static AcikDava.HukukMcp.PublicCatalogServer;

namespace AcikDava.HukukMcp;

internal sealed class PublicResearchToolCalls(
    string catalogResult,
    SourceSearchPlan sourcePlan,
    OfficialSourceGuidance guidance,
    PublicSearch? search,
    PublicDecisionReader? reader,
    InstitutionReader? institutions,
    LocalSearchIndex? publicIndex,
    PublicCacheTools cache,
    TradeRegistryGazetteTools? tradeRegistry,
    bool interactivePublicApproval = false)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly PublicSearchToolCalls searchTools = new(search, guidance, interactivePublicApproval);
    private readonly PublicDocumentToolCalls documentTools = new(reader, institutions, guidance);
    private readonly PublicCitationVerifier citations = new(search, reader, institutions, TimeProvider.System);

    internal async ValueTask<CallToolResult> Run(CallToolRequestParams? parameters, CancellationToken cancellation,
        McpServer? interactiveServer = null)
    {
        if (parameters?.Name == ToolName && parameters.Arguments is not { Count: > 0 })
        {
            return Success(catalogResult);
        }

        var name = parameters?.Name;
        if (name is not (ToolName or CitationRequest.Tool or LocalSearchRequest.Tool or TradeRegistryGazetteTools.Tool) &&
            !PublicSearchToolCalls.Handles(name) && !PublicDocumentToolCalls.Handles(name) && !PublicCacheTools.Handles(name))
        {
            return Error("invalid-tool", "Araç kullanılamıyor veya parametreler geçersiz.");
        }

        OfficialSource? activeSource = null;
        try
        {
            var arguments = JsonSerializer.SerializeToElement(parameters!.Arguments, Json);
            if (name == ToolName)
                return StructuredSuccess(sourcePlan.Build(arguments));
            if (PublicCacheTools.Handles(parameters.Name))
                return cache.Run(parameters.Name, arguments, cancellation);
            if (parameters.Name == TradeRegistryGazetteTools.Tool)
            {
                if (tradeRegistry is null)
                    throw TradeRegistryGazetteTools.Review();
                return tradeRegistry.Run(arguments, cancellation);
            }
            if (parameters.Name == LocalSearchRequest.Tool)
            {
                var local = LocalSearchRequest.Parse(arguments, allowBulletin: true);
                if (publicIndex is not { Corpus: LocalCorpus.Public })
                    return Error("needs-review", ResearchMessages.Get(ResearchMessages.LocalIndexApproval));
                if (local.Bulletin is { } range)
                    return StructuredSuccess(publicIndex.SearchBulletins(local, range, cancellation));
                return Success(JsonSerializer.Serialize(await publicIndex.Search(local, cancellation), Json));
            }
            if (parameters.Name == CitationRequest.Tool)
            {
                var citation = CitationRequest.Parse(arguments);
                return StructuredSuccess(await citations.Run(citation, cancellation));
            }
            if (PublicSearchToolCalls.Handles(parameters.Name))
                return await searchTools.Run(parameters.Name, arguments, SelectSource, cancellation, interactiveServer);
            return await documentTools.Run(parameters.Name, arguments, SelectSource, cancellation);
        }
        catch (ResearchFailure error)
        {
            var fallback = OfficialSourceGuidance.ForFailure(activeSource, error.Code);
            var issueDraft = OfficialSupportDraft.Create(fallback, parameters!.Name, error, TimeProvider.System);
            return Error(error.Code, error.Message, error.RetryAt, fallback, issueDraft, error.FailureKind);
        }
        catch (JsonException)
        {
            return Error("invalid-parameters", "Kamu araması parametreleri geçersiz.");
        }

        void SelectSource(OfficialSource? source) => activeSource = source;
    }
}
