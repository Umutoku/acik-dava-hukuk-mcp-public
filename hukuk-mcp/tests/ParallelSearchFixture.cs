using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcikDava.HukukMcp;
using ModelContextProtocol.Server;

internal static class ParallelSearchFixture
{
    internal static async Task Run(string directory)
    {
        var clock = TimeProvider.System;
        using var handler = new SearchHandler();
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(directory, clock), clock, new PublicNetworkJournal(directory));
        var options = ResearchMcpOptions.Parse(["--state-directory", directory, ResearchMcpOptions.BatchApprovalFlag, """
            {"searches":[{"source":"yargitay","query":"sentetik","filters":{"court":"3. Daire"}},{"source":"danistay","query":"sentetik"},
                         {"source":"aym-norm","query":"sentetik"}],"maxPages":2}
            """,
            "--approve-search", """{"source":"danistay","query":"tekrar","page":1}""",
            "--approve-search", """{"source":"danistay","query":"tekrar","page":2}""",
            "--approve-search", """{"source":"danistay","query":"tekrar","page":3}""",
            "--approve-search", """{"source":"yargitay","query":"sentetik iptal"}""",
            "--approve-search", """{"source":"danistay","query":"sentetik iptal"}""",
            "--approve-search", """{"source":"yargitay","query":"sentetik devam"}""",
            "--approve-search", """{"source":"danistay","query":"sentetik boş sonuç"}""",
            "--approve-search", """
            {"source":"yargitay","query":"kira tespit davası","filters":{"court":"3. Daire","from":"2021-01-01","to":"2021-12-31"}}
            """,
            "--approve-search", """
            {"source":"yargitay","query":"kira bedelinin tespiti","filters":{"court":"3. Daire","from":"2021-01-01","to":"2021-12-31"}}
            """,
            "--approve-search", """{"source":"danistay","query":"işe iade"}""",
            ResearchMcpOptions.BatchApprovalFlag, """
            {"searches":[{"source":"yargitay","query":"konaklama hizmeti"},{"source":"danistay","query":"kira tespit davası"}]}
            """,
            ResearchMcpOptions.BatchApprovalFlag, """
            {"searches":[{"source":"yargitay","query":"konaklama hizmeti alımı"},{"source":"danistay","query":"kira bedelinin tespiti"}]}
            """,
            "--approve-search", """{"source":"yargitay","query":"kıdem tazminatı","filters":{"court":"3. Daire"}}""",
            "--approve-search", """{"source":"danistay","query":"işe iade","filters":{"kararNo":"2021/123"}}""",
            "--approve-search", """{"source":"danistay","query":"kira bedeli tespiti"}"""]);
        var search = new PublicSearch(new OfficialSearchClient(transport, clock), options.SearchApprovals, clock);
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        await using var server = McpServer.Create(new StreamServerTransport(input, output, AppInfo.PublicMcpName),
            PublicCatalogServer.CreateOptions(search, null, null, null, new(null, null, clock)));
        await server.RunAsync();
    }

    private sealed class SearchHandler : HttpMessageHandler
    {
        private readonly TaskCompletionSource bedestenStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource aymStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private long previousStart;
        private int active;
        private int aymCalls;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri?.Host == OfficialBudgetHosts.Aym)
            {
                if (Interlocked.Increment(ref aymCalls) != 1)
                    throw new InvalidOperationException("Provider cooldown was bypassed.");
                aymStarted.TrySetResult();
                await bedestenStarted.Task.WaitAsync(TimeSpan.FromSeconds(4), token);
                return new(HttpStatusCode.TooManyRequests)
                {
                    Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(1)) }
                };
            }

            if (request.RequestUri?.Host != OfficialBudgetHosts.Bedesten)
                throw new InvalidOperationException("Unexpected fixture destination.");
            if (Interlocked.Increment(ref active) != 1)
                throw new InvalidOperationException("Two requests to the same host overlapped.");
            try
            {
                var now = Stopwatch.GetTimestamp();
                var previous = Interlocked.Exchange(ref previousStart, now);
                if (previous != 0 && Stopwatch.GetElapsedTime(previous, now) < TimeSpan.FromMilliseconds(1950))
                    throw new InvalidOperationException("The host request interval was skipped.");
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
                var data = body.RootElement.GetProperty("data");
                var page = data.GetProperty("pageNumber").GetInt32();
                var type = data.GetProperty("itemTypeList")[0].GetString();
                var phrase = data.GetProperty("phrase").GetString();
                if (phrase == "sentetik iptal")
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    throw new InvalidOperationException("A cancelled request cannot produce a response.");
                }

                if (phrase == "sentetik")
                {
                    bedestenStarted.TrySetResult();
                    await aymStarted.Task.WaitAsync(TimeSpan.FromSeconds(4), token);
                }
                var isDanistay = type == BedestenSource.SelectCourtTypes("danistay")[0];
                var repeat = phrase == "tekrar";
                if (page > 2 || isDanistay && !repeat && page != 1)
                    throw new InvalidOperationException("An unapproved or unnecessary page reached the network.");
                var id = isDanistay ? "51" : (40 + page).ToString();
                var empty = phrase is "sentetik boş sonuç" or "kira tespit davası" or "işe iade" or "kira bedeli tespiti" or
                    "konaklama hizmeti" || isDanistay && phrase == "kira bedelinin tespiti";
                var recovered = phrase is "kira bedelinin tespiti" or "konaklama hizmeti alımı";
                return new(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new
                    {
                        data = new
                        {
                            total = empty ? 0 : isDanistay && !repeat || phrase == "sentetik devam" || recovered ? 1 : 15,
                            emsalKararList = new[]
                            {
                                new { documentId = id, itemType = new { name = type },
                                    birimAdi = !isDanistay && page == 1 && !recovered ? "4. Daire" : "3. Daire",
                                    esasNo = $"2020/{id}", kararNo = $"2021/{id}", kararTarihiStr = "01.02.2021" }
                            }.Where(_ => !empty)
                        }
                    })
                };
            }
            finally { Interlocked.Decrement(ref active); }
        }
    }
}
