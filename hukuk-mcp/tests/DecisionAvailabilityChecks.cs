using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class DecisionAvailabilityChecks
{
    internal static async Task Run(string directory)
    {
        var guidance = new OfficialSourceGuidance(OfficialSource.ReadCatalog());
        var k02 = new SearchRequest("yargitay", "tahliye taahhüdü", 1, new());
        var k07 = new SearchRequest("yargitay", "haksız rekabet", 1, new());
        var norm = new SearchRequest("aym-norm", "mülkiyet", 1, new());
        var manual = new SearchRequest("uyap-esatis", "Ankara taşınmaz", 1, new());
        var clock = new ManualClock { Now = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero) };
        var until = clock.Now.AddSeconds(90);
        int bedesten = 0, aym = 0;
        using var http = new HttpClient(new StubHandler(message =>
        {
            if (message.RequestUri?.AbsoluteUri == CourtPortalSearchClient.AymEndpoint)
            {
                aym++;
                return Json("""
                    {"total":1,"data":[{"kararTipi":"NormDenetimi","id":"20ff43d6-2805-4044-9bfd-4012b5823b49",
                     "esasNo":"2025/237","kararNo":"2026/130","kararTarihi":"2026-06-04"}]}
                    """);
            }
            if (message.RequestUri?.Host != OfficialBudgetHosts.Bedesten)
                throw new Exception("Unexpected request.");
            return ++bedesten switch
            {
                1 => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                    { Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(90)) } },
                2 => Json("""{"data":{"total":0,"emsalKararList":[]}}"""),
                3 => throw new TaskCanceledException(),
                4 => new HttpResponseMessage(HttpStatusCode.Forbidden),
                _ => throw new Exception("Unexpected retry.")
            };
        }));
        var client = new OfficialSearchClient(new OfficialTransport(http, new RequestBudget(directory, clock), clock), clock);
        var search = new PublicSearch(client, [k02, k07, norm], clock);
        var batch = new PublicSearchBatch(search, clock, guidance);
        var first = await Query(k02, norm, manual);
        var runs = first.GetProperty("runs");
        if (first.GetProperty("status").GetString() != "partial" || first.GetProperty("cards").GetArrayLength() != 1 ||
            runs[0].GetProperty("status").GetString() != "rate-limited" || runs[0].GetProperty("retryAt").GetDateTimeOffset() != until ||
            runs[1].GetProperty("status").GetString() != "ok" || runs[2].GetProperty("status").GetString() != "manual-source" ||
            bedesten != 1 || aym != 1)
            throw new Exception("K02 suppressed an independent source or lost the cooldown.");

        clock.Now = until.AddMilliseconds(-1);
        await Expect(k07, "rate-limited", 1);
        clock.Now = until;
        await Expect(k07, "no-results", 2);
        foreach (var status in new[] { "timeout", "blocked" })
        {
            clock.Now += RequestBudget.MinimumInterval;
            search.Grant([k02]);
            await Expect(k02, status, status == "timeout" ? 3 : 4);
        }
        Console.WriteLine("Decision availability OK · K02 429 · K07 boundary · AYM isolated · manual/empty/timeout/blocked");

        async Task<JsonElement> Query(params SearchRequest[] requests) =>
            JsonSerializer.SerializeToElement(await batch.Run(new(requests, null, SearchBatchInput.NarrowMode),
                CancellationToken.None), new JsonSerializerOptions(JsonSerializerDefaults.Web));

        async Task Expect(SearchRequest request, string status, int calls)
        {
            var actual = (await Query(request)).GetProperty("runs")[0].GetProperty("status").GetString();
            if (actual != status || bedesten != calls)
                throw new Exception($"Expected {status} with {calls} calls, got {actual} with {bedesten}.");
        }
    }

    private static HttpResponseMessage Json(string content) =>
        new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
}
