using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AcikDava.HukukMcp;

internal static class PublicCatalogServer
{
    internal const string ToolName = "public_source_list";
    internal const string SearchTool = "public_search";
    internal const string ReadDocumentTool = "public_read";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static McpServerOptions CreateOptions(PublicSearch? search, PublicDecisionReader? reader, InstitutionReader? institutions,
        LocalSearchIndex? publicIndex, PublicCacheTools cache, TradeRegistryGazetteTools? tradeRegistry = null,
        bool interactivePublicApproval = false)
    {
        var tools = ReadPublicTools();
        var sources = OfficialSource.ReadCatalog();
        var guidance = new OfficialSourceGuidance(sources);
        var result = SerializeCatalog(sources);

        var calls = new PublicResearchToolCalls(result, new SourceSearchPlan(sources), guidance, search, reader, institutions,
            publicIndex, cache, tradeRegistry, interactivePublicApproval);

        return new McpServerOptions
        {
            ServerInfo = new() { Name = AppInfo.PublicMcpName, Version = AppInfo.Version },
            ServerInstructions = ResearchMessages.Get(ResearchMessages.McpPublicServerInstructions),
            Capabilities = new() { Tools = new() { ListChanged = false }, Resources = new() { ListChanged = false } },
            Handlers = new()
            {
                ListToolsHandler = (_, _) => ValueTask.FromResult(
                    new ListToolsResult { Tools = tools }),
                ListResourcesHandler = (_, _) => ValueTask.FromResult(
                    new ListResourcesResult { Resources = [PublicCacheTools.DescribeResource()] }),
                ReadResourceHandler = (context, _) => ValueTask.FromResult(PublicCacheTools.ReadResource(context.Params?.Uri)),
                CallToolHandler = (context, cancellation) => calls.Run(context.Params, cancellation,
                    interactivePublicApproval ? context.Server : null)
            }
        };
    }

    private static Tool[] ReadPublicTools() =>
        new[]
        {
            ToolName, SearchTool, SearchBatchInput.BatchTool, SearchBatchInput.RefineTool, ReadDocumentTool,
            InstitutionRequest.ArticleTool, InstitutionRequest.EuTool, InstitutionRequest.CourtTool, InstitutionRequest.PreviewTool,
            CitationRequest.Tool,
            LocalSearchRequest.Tool, PublicCacheTools.ReferenceTool, PublicCacheTools.ListTool, TradeRegistryGazetteTools.Tool
        }.Select(McpToolProtocol.ReadTool).ToArray();

    private static string SerializeCatalog(IEnumerable<OfficialSource> sources) =>
        JsonSerializer.Serialize(new
        {
            sources = sources.Select(source => new
            {
                source.Id,
                source.Name,
                source.Url,
                source.Kind,
                adapter = source.Id is "bedesten" or "yargitay" or "danistay" or "istinaf" or "yerel" or
                    CourtDecisionSources.CourtOfCassation or CourtDecisionSources.CouncilOfState or CourtDecisionSources.UyapPrecedent or
                    CourtDecisionSources.AymNorm or CourtDecisionSources.AymIndividual ? "search-read" :
                    source.StandaloneAccess switch { "approved-search" => "search", "approved-identifier" => "identifier", _ => "manual" },
                scope = source.Access
            }),
            directory = sources.Select(source => new
            {
                source.Id,
                source.Name,
                source.Url,
                access = source.StandaloneAccess == "catalog-only" ? "browser-link" : source.StandaloneAccess,
                reuse = source.Reuse,
                scope = source.Access,
                status = source.StandaloneAccess == "catalog-only" ? "manual" : "needs-review",
                lastObserved = (object?)null,
                source.StandaloneAccess,
                source.Filters
            }),
            notice = "Katalog ağ isteği yapmaz. Canlı arama yalnız önceden onaylı kaynak, sorgu, sayfa ve filtreyle çalışır."
        }, Json);
}
