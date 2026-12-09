using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AcikDava.HukukMcp;
using ModelContextProtocol.Server;

internal static class InteractiveApprovalFixture
{
    internal const string Rejected = "izin verilmeyen sorgu";
    internal const string First = "emsal deneyi";
    internal const string Second = "yayımlanmış emsal";

    internal static async Task Run(string directory)
    {
        var clock = TimeProvider.System;
        using var handler = new FixturePublisher();
        using var client = new HttpClient(handler);
        var transport = new OfficialTransport(client, new RequestBudget(directory, clock), clock,
            new PublicNetworkJournal(directory));
        var search = new PublicSearch(new OfficialSearchClient(transport, clock), [], clock);
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        await using var server = McpServer.Create(new StreamServerTransport(input, output, AppInfo.PublicMcpName),
            PublicCatalogServer.CreateOptions(search, null, null, null, new(null, null, clock), interactivePublicApproval: true));
        await server.RunAsync();
    }

    private sealed class FixturePublisher : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.Host != OfficialBudgetHosts.Bedesten)
                throw new InvalidOperationException("A different destination was requested.");
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var data = body.RootElement.GetProperty("data");
            var query = data.GetProperty("phrase").GetString();
            if (query is not (First or Second))
                throw new InvalidOperationException("The declined or unapproved query reached the publisher.");

            var page = data.GetProperty("pageNumber").GetInt32();
            var type = data.GetProperty("itemTypeList")[0].GetString();
            var id = (query == First ? "83" : "84") + page.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    data = new
                    {
                        total = 10,
                        emsalKararList = new[]
                        {
                            new { documentId = id, itemType = new { name = type }, birimAdi = "3. Daire",
                                esasNo = "2026/12", kararNo = "2026/13", kararTarihiStr = "03.02.2026" }
                        }
                    }
                })
            };
        }
    }
}
