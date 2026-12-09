using System.Text.Json;
using ModelContextProtocol.Server;

namespace AcikDava.HukukMcp;

internal static class ResearchMcpHost
{
    internal static async Task<int> Run(string[] args)
    {
        ResearchMcpOptions options;
        try
        {
            options = ResearchMcpOptions.Parse(args);
        }
        catch (Exception error) when (error is ArgumentException or JsonException or ResearchFailure)
        {
            Console.Error.WriteLine(ResearchMessages.Get(ResearchMessages.StartupArguments));
            return 2;
        }

        using var http = OfficialNetwork.CreateClient();
        var clock = TimeProvider.System;
        var publicCache = options.PublicCacheDirectory is null ? null : new PublicCacheStore(options.PublicCacheDirectory);
        var transport = options.StateDirectory is null ? null :
            OfficialNetwork.CreateTransport(http, clock, options.StateDirectory);
        var search = transport is null || options.StateDirectory is null ? null :
            new PublicSearch(new OfficialSearchClient(transport, clock, new CompetitionOpenDataset(options.StateDirectory, clock)),
                options.SearchApprovals, clock, publicCache);
        var reader = transport is null || search is null ? null :
            new PublicDecisionReader(new OfficialDecisionClient(transport, clock), search, options.ReadApprovals,
                publicCache, options.BedestenReferences);
        var institutionReader = transport is null ? null : new InstitutionReader(transport, clock, options.InstitutionApprovals, publicCache);
        var publicIndex = options.PublicManifest is null ? null : new LocalSearchIndex(options.PublicManifest, LocalCorpus.Public);
        var tradeRegistry = options.TradeRegistryApproval is null ? null : new TradeRegistryGazetteTools(options.TradeRegistryApproval, clock);

        using var stdin = Console.OpenStandardInput();
        using var stdout = Console.OpenStandardOutput();
        await using var server = McpServer.Create(
            new StreamServerTransport(stdin, stdout, AppInfo.PublicMcpName),
            PublicCatalogServer.CreateOptions(search, reader, institutionReader, publicIndex, new(publicCache, options.ReferenceApproval, clock),
                tradeRegistry, options.InteractivePublicApproval));

        await server.RunAsync();
        return 0;
    }
}
