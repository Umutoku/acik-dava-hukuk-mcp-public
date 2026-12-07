using System.Diagnostics;
using System.Text.Json;
using AcikDava.HukukMcp;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

internal static class PackageClientChecks
{
    internal static async Task Run(string manifest, string workingDirectory, string version, string executable, string[] arguments)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var stateDirectory = Path.Combine(workingDirectory, "offline-state-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments.Concat(["--public-index-manifest", manifest, "--state-directory", stateDirectory]))
            start.ArgumentList.Add(argument);

        using var server = Process.Start(start) ?? throw new InvalidOperationException("Could not start the package.");
        try
        {
            await CheckProtocol(server, version, timeout.Token);
            server.StandardInput.BaseStream.Dispose();
            await server.WaitForExitAsync(timeout.Token);
            if (server.ExitCode != 0)
                throw new InvalidOperationException($"The server exited with {server.ExitCode}.");
            if (Directory.Exists(stateDirectory))
                throw new InvalidOperationException("The unapproved packaged MCP session created public network or request budget state.");
            Console.WriteLine("Unapproved packaged MCP session OK · no public network journal or request budget state");
        }
        finally
        {
            if (!server.HasExited)
            {
                server.Kill(entireProcessTree: true);
                await server.WaitForExitAsync();
            }
        }
    }

    private static async Task CheckProtocol(Process server, string version, CancellationToken cancellation)
    {
        var transport = new StreamClientTransport(server.StandardInput.BaseStream, server.StandardOutput.BaseStream);
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: cancellation);
        if (client.ServerInfo is not { Name: "acik-dava-hukuk" } || client.ServerInfo.Version != version)
            throw new InvalidOperationException("Unexpected packaged MCP server identity.");
        var tools = await client.ListToolsAsync(cancellationToken: cancellation);
        const int expectedToolCount = 14;
        if (tools.Count != expectedToolCount || tools.Any(tool => tool.Name == "petition_compare") ||
            !tools.Any(tool => tool.Name == "public_local_search") ||
            !tools.Any(tool => tool.Name == "public_cache_list") || !tools.Any(tool => tool.Name == "public_local_reference") ||
            !tools.Any(tool => tool.Name == TradeRegistryGazetteTools.Tool))
            throw new InvalidOperationException("The packaged MCP server exposed an unexpected tool set.");

        var searchSources = tools.Single(tool => tool.Name == "public_search").ProtocolTool.InputSchema
            .GetProperty("properties").GetProperty("source").GetProperty("enum")
            .EnumerateArray().Select(source => source.GetString()).ToHashSet(StringComparer.Ordinal);
        if (!searchSources.IsSupersetOf(["ekap-tender-detail", "meb-direct-procurement", "inebolu-sale-archive", "kocaeli-sale-archive", "sweden-case", "consumer-council", "masak", "tcmb-payments", "competition-decisions",
                "kvkk-decisions", "gib", "btk", "bddk", "epdk", "kdk", "tihek", "tbb",
                "hsk", "public-ethics", "rtuk", "seddk", "turkpatent",
                "sgk", "iskur", "kgk", "tspb", "spk-ilke", "ysk", "sbb-yillik", "inhak-aihm", "aym-political",
                "trade-remedy", "trade-safeguard", "titck", "eu-legislation-text", "ted-notices",
                "eu-competition", "edpb-register", "hudoc-exec", "eu-competition-data", "ohchr-juris", "ecli-nl", "ecli-de", "ecli-at", "ecli-be", "ankara-university-thesis", "hacettepe-thesis", "yok-thesis", "uyap-esatis", "finlex-privacy-decision", "finlex-treaty", "ecli-fi", "mfa-treaties", "ilo-tr-ministry", "sweden-case", "uk-legislation",
                "un-treaties", "hcch-status", "ilo-unts", "uncitral-clout", "wto-dispute", "icsid-case", "wipo-udrp",
                "govinfo-publication", "govinfo-bill-status", "danistay-bulletin", "aym-norm-notice",
                "judicial-assistance", "work-permit-criteria", "migration-publications", "customs-circulars"]))
            throw new InvalidOperationException("The packaged search contract lost an official publication source.");

        var catalogue = await client.CallToolAsync("public_source_list", cancellationToken: cancellation);
        using var sources = ReadText(catalogue);
        const int expectedSourceCount = 128;
        if (sources.RootElement.GetProperty("directory").GetArrayLength() != expectedSourceCount)
            throw new InvalidOperationException("The published package lost its embedded source catalog.");

        var local = await client.CallToolAsync("public_local_search",
            new Dictionary<string, object?> { ["query"] = "kurulum" }, cancellationToken: cancellation);
        using var hit = ReadText(local);
        if (hit.RootElement.GetProperty("hits").EnumerateArray().Single().GetProperty("id").GetString() != "package-fixture")
            throw new InvalidOperationException("The packaged MCP client did not receive the synthetic local source.");

        var national = sources.RootElement.GetProperty("directory").EnumerateArray();
        var nationalAccess = national.Where(source => source.GetProperty("id").GetString() is "uyap-esatis" or "yok-thesis")
            .ToDictionary(source => source.GetProperty("id").GetString()!, source => source.GetProperty("access").GetString());
        if (nationalAccess.GetValueOrDefault("uyap-esatis") != "browser-link" ||
            nationalAccess.GetValueOrDefault("yok-thesis") != "approved-search")
            throw new InvalidOperationException("The packaged source directory lost the national access modes.");

        var batch = await client.CallToolAsync("public_search_batch", new Dictionary<string, object?>
        {
            ["searches"] = new[]
            {
                new { source = "uyap-esatis", query = "Ankara taşınmaz" },
                new { source = "yok-thesis", query = "258146" },
                new { source = OfficialSourceGuidance.Normlex, query = "C087" }
            }
        }, cancellationToken: cancellation);
        using var mixed = ReadText(batch);
        var runs = mixed.RootElement.GetProperty("runs");
        var localEvidence = runs[0].GetProperty("guidance").GetProperty("localEvidence");
        if (runs.EnumerateArray().Select(run => run.GetProperty("status").GetString()).ToArray() is not
                ["manual-source", "needs-review", "manual-source"] ||
            runs[0].GetProperty("guidance").GetProperty("instructions").GetProperty("relatedLinks")[0].GetProperty("url").GetString()
                != "https://www.ilan.gov.tr/ilan/tum-ilanlar?as=UYAP" ||
            localEvidence.GetProperty("command").GetString() != UyapSaleNoticePreview.Command ||
            localEvidence.GetProperty("instruction").GetString()?.Length is null or < 20)
            throw new InvalidOperationException("The packaged client lost per-source guidance or local approval isolation.");

        var normlexGuidance = runs[2].GetProperty("guidance");
        var normlexLinks = normlexGuidance.GetProperty("instructions").GetProperty("relatedLinks").EnumerateArray()
            .Select(link => link.GetProperty("url").GetString()).ToHashSet(StringComparer.Ordinal);
        if (!normlexLinks.IsSupersetOf([IloCeacrPdfPreview.PublicationUrl, OfficialSourceGuidance.NormlexRatifications,
                OfficialSourceGuidance.NormlexCountryComments]) ||
            normlexGuidance.GetProperty("localEvidence").GetProperty("command").GetString() != IloCeacrPdfPreview.Command)
            throw new InvalidOperationException("The packaged client lost the official CEACR report or its local reader.");

        Console.WriteLine($"MCP SDK OK · {client.ServerInfo.Name} {version} · {expectedToolCount} tools · {expectedSourceCount} sources · local search and official source guidance");
    }

    private static JsonDocument ReadText(CallToolResult result) =>
        result is { IsError: not true, Content: [TextContentBlock text] }
            ? JsonDocument.Parse(text.Text)
            : throw new InvalidOperationException("Expected a successful JSON text tool result.");
}
