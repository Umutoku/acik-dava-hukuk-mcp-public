using System.Net;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class SearchChecks
{
    internal static async Task Run(string directory, ManualClock clock)
    {
        var rows = """
            {"data":{"total":10,"emsalKararList":[
              {"documentId":"11","itemType":{"name":"YARGITAYKARARI"},"birimAdi":"3. Hukuk Dairesi",
               "esasNo":"2020/123","kararNo":"2020/456","kararTarihiStr":"01.02.2020"},
              {"documentId":"12","itemType":{"name":"YARGITAYKARARI"},"birimAdi":"13. Hukuk Dairesi",
               "esasNo":"2020/123","kararNo":"2020/456","kararTarihiStr":"01.02.2020"}
            ]}}
            """;
        var handler = new HeldResponse(request =>
        {
            if (request.Method != HttpMethod.Post ||
                request.RequestUri?.AbsoluteUri != "https://bedesten.adalet.gov.tr/emsal-karar/searchDocuments")
            {
                throw new Exception("Unexpected destination.");
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(rows, Encoding.UTF8, "application/json")
            };
        });
        using var http = new HttpClient(handler);
        var budget = new RequestBudget(directory, clock);
        var transport = new OfficialTransport(http, budget, clock);
        var client = new OfficialSearchClient(transport, clock);
        var input = new SearchRequest("yargitay", "genel sorgu", 1,
            new("3. Hukuk Dairesi", "2020/123", "2020/456", "2020-01-01", "2020-02-01", "decision", "TUR"));
        var second = input with { Filters = new(Court: "Eşleşmez Daire") };
        var historical = input with { Filters = new(EffectiveOn: "2020-01-01") };
        var search = new PublicSearch(client, [input, second, historical], clock);
        try
        {
            await search.Run(input with { Query = "onaysız" }, CancellationToken.None);
            throw new Exception("Unapproved query reached search.");
        }
        catch (ResearchFailure error) when (error.Code == "needs-review" && handler.Calls == 0) { }

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var firstCall = search.Run(input, CancellationToken.None);
        var joinedCall = search.Run(second, CancellationToken.None);
        if (handler.Calls != 1 || joinedCall.IsCompleted)
            throw new Exception("Concurrent approved searches did not join the pending request.");
        handler.Release();
        var first = JsonSerializer.SerializeToElement(await firstCall, options);
        if ((await joinedCall).Status != "page-filter-empty")
            throw new Exception("A joined request lost its own approved filters.");
        if (first.GetProperty("sources").GetArrayLength() != 1 ||
            first.GetProperty("sources")[0].GetProperty("id").GetString() != "bedesten:11" ||
            first.GetProperty("filter").GetProperty("scope").GetString() != "returned-page-only" ||
            first.GetProperty("total").GetInt32() != 10 ||
            !first.GetProperty("hasMore").GetBoolean())
        {
            throw new Exception("Decision filters or pagination failed.");
        }

        var cached = JsonSerializer.SerializeToElement(await search.Run(second, CancellationToken.None), options);
        var date = JsonSerializer.SerializeToElement(await search.Run(historical, CancellationToken.None), options);
        if (handler.Calls != 1 || !cached.GetProperty("cached").GetBoolean() ||
            cached.GetProperty("status").GetString() != "page-filter-empty" ||
            date.GetProperty("status").GetString() != "effective-date-unverified")
        {
            throw new Exception("Filtered cache reuse or effective date status failed.");
        }

        try
        {
            await search.Run(input with { Filters = new() }, CancellationToken.None);
            throw new Exception("Cached results changed the approved scope.");
        }
        catch (ResearchFailure error) when (error.Code == "needs-review" && handler.Calls == 1) { }

        var guidance = new OfficialSourceGuidance(OfficialSource.ReadCatalog());
        using var batchInput = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            searches = new[] { SearchBatchInput.ToWire(new("uyap-esatis", "Ankara taşınmaz", 1, new())),
                SearchBatchInput.ToWire(new("ilo", "C087", 1, new())),
                SearchBatchInput.ToWire(new("wipo-lex", "marka", 1, new())),
                SearchBatchInput.ToWire(new("congress-bills", "H.R. 815", 1, new())), SearchBatchInput.ToWire(input) }
        }, options));
        var mixedBatch = SearchBatchInput.Parse(batchInput.RootElement, refine: false, guidance);
        var batch = JsonSerializer.SerializeToElement(await new PublicSearchBatch(search, clock, guidance)
            .Run(mixedBatch, CancellationToken.None), options);
        var runs = batch.GetProperty("runs");
        string[] expectedManualUrls = ["https://esatis.uyap.gov.tr/", "https://normlex.ilo.org/",
            "https://www.wipo.int/en/web/wipolex/index", "https://www.congress.gov/"];
        for (var index = 0; index < expectedManualUrls.Length; index++)
        {
            var sourceGuidance = runs[index].GetProperty("guidance");
            if (runs[index].GetProperty("status").GetString() != "manual-source" ||
                sourceGuidance.GetProperty("action").GetString() != "browser-link" ||
                sourceGuidance.GetProperty("sourceUrl").GetString() != expectedManualUrls[index] ||
                sourceGuidance.GetProperty("instructions").GetProperty("steps").GetArrayLength() == 0)
                throw new Exception("Expected the catalogue-only source to return official browser guidance.");
        }
        if (!runs[4].GetProperty("cached").GetBoolean() || handler.Calls != 1 ||
            batch.GetProperty("status").GetString() != "partial" ||
            batch.GetProperty("cards").GetArrayLength() != 1)
            throw new Exception("A manual source stopped an approved source or triggered an HTTP request.");

        await CheckSharedCancellation(Path.Combine(directory, "shared-cancellation"), clock, rows);
        Console.WriteLine("Search OK · approval · filter/pagination · pending query and cache reuse · historical status");
    }

    private static async Task CheckSharedCancellation(string directory, ManualClock clock, string rows)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var firstCaller = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        using var handler = new HeldResponse(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent(rows, Encoding.UTF8, "application/json")
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(directory, clock), clock);
        var first = new SearchRequest("yargitay", "sentetik ortak arama", 1, new(Court: "3. Hukuk Dairesi"));
        var second = first with { Filters = new(Court: "13. Hukuk Dairesi") };
        var search = new PublicSearch(new OfficialSearchClient(transport, clock), [first], clock);
        if (!search.HasApproval(first) || search.HasApproval(second))
            throw new Exception("Only the pre-approved query should have approval.");
        search.Grant([second]);
        var cancelled = search.Run(first, firstCaller.Token);
        var surviving = search.Run(second, deadline.Token);
        if (handler.Calls != 1 || surviving.IsCompleted)
            throw new Exception("The approved caller should join the pending network request.");

        firstCaller.Cancel();
        try
        {
            await cancelled;
            throw new Exception("The cancelled caller still received a response.");
        }
        catch (OperationCanceledException) when (!deadline.IsCancellationRequested) { }

        handler.Release();
        var result = await surviving;
        var replay = await search.Run(first, deadline.Token);
        if (handler.Calls != 1 || result.Sources is not [{ Id: "bedesten:12" }] ||
            !replay.Cached || replay.Sources is not [{ Id: "bedesten:11" }] || !search.HasApproval(first))
            throw new Exception("Cancelling the initiating caller interrupted the approved waiter or changed its filter.");

        var later = first with { Query = "sentetik henüz başlamamış arama" };
        search.Grant([later]);
        try
        {
            await search.Run(later, new CancellationToken(true));
            throw new Exception("A pre-cancelled request completed normally.");
        }
        catch (OperationCanceledException) when (handler.Calls == 1 && search.HasApproval(later)) { }
    }

    private sealed class HeldResponse(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        private readonly TaskCompletionSource completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Calls { get; private set; }
        internal void Release() => completed.SetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            await completed.Task.WaitAsync(cancellationToken);
            return respond(request);
        }
    }
}
