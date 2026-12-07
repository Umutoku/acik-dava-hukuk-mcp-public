using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;
using static AcikDava.HukukMcp.PublicInstitutionPublications;

internal static class PublicInstitutionPublicationChecks
{
    internal static async Task Run()
    {
        await Check(JudicialAssistance, "69/2 EK-6", "69/2 EK-6", """
            <div class="sayfa-baslik">Uluslararası Ceza İstinabe İşlemlerinde 69/2 Genelge ve örnekleri</div>
            <div class="document-baslik"><a href="/Resimler/SayfaDokuman/69-2.doc">Ceza istinabe genelge - Ana Metin</a></div>
            <div class="document-baslik"><a href="/Resimler/SayfaDokuman/ek6.doc">EK-6 İkili Anlaşmalar</a></div>
            """, "Ana Metin", "Farklı Belge");
        await Check(WorkPermit, "veri tabanı", "1. Bilişim sektörü / 1.1", """
            <h1>Çalışma İzni Değerlendirme Kriterleri</h1>
            <div class="accordion-content-wrapper">
            <div class="accordion-body"><strong>1. Bilişim sektörü</strong></div>
            <div class="accordion-body">1.1. Veri tabanı uzmanlığı için koşullar. (03.08.2026 tarihi itibarıyla yürürlüktedir.)</div>
            <div class="accordion-body">1.2. Yazılım için ayrı koşullar.</div></div>
            """, "Değerlendirme Kriterleri", "Duyurular", "2026-08-03");
        await Check(Migration, "2014/6883", "2014/6883",
            "<p>22 Ekim 2014 Sayı : 29153</p><p>Karar Sayısı : 2014/6883</p><p>Geçici Koruma Yönetmeliği</p>",
            "29153", "29154", "2014-10-22");
        await Check(Customs, "2026/7", "2026/7", """
            <table><tr><td>2026 Yılı Genelgeleri</td><td>Sayı No</td><td>Tarihi</td><td></td></tr>
            <tr><td>Havayolu Gümrük Beyan Sistemi</td><td>2026/7</td><td>27.02.2026</td>
            <td><a href="https://ticaret.gov.tr/data/circular.pdf">Detay</a><a href="https://ticaret.gov.tr/data/annex.docx">Ek</a></td></tr>
            <tr><td>Başka genelge</td><td>2026/70</td><td>28.02.2026</td>
            <td><a href="https://ticaret.gov.tr/data/other.pdf">Detay</a></td></tr>
            <tr><td>Yayımcıda hatalı tarih</td><td>2026/11</td><td>05.10..2026</td>
            <td><a href="https://ticaret.gov.tr/data/eleven.pdf">Detay</a></td></tr></table>
            """, "https://ticaret.gov.tr/data/circular.pdf", "https://example.invalid/data/circular.pdf", "2026-02-27");
        await CheckSearchLifecycle();
        Console.WriteLine("Public institution publications OK · four publishers · pagination, cache isolation and batch failure recovery");
    }

    private static async Task CheckSearchLifecycle()
    {
        var root = Directory.CreateTempSubdirectory("hukuk-publications-lifecycle-");
        try
        {
            var clock = new ManualClock { Now = DateTimeOffset.UtcNow };
            var rows = string.Concat(Enumerable.Range(1, 12).Select(number =>
                $"""<tr><td>Genelge {number}</td><td>2026/{number}</td><td>{number:00}.02.2026</td><td><a href="https://ticaret.gov.tr/data/{number}.pdf">Detay</a></td></tr>"""));
            var customs = $"<table><tr><td>2026 Yılı Genelgeleri</td><td>Sayı No</td><td>Tarihi</td><td></td></tr>{rows}</table>";
            var (customsCalls, gazetteCalls) = (0, 0);
            var customsStatus = HttpStatusCode.OK;
            var customsBody = customs;
            using var http = new HttpClient(new StubHandler(request =>
            {
                if (request.RequestUri?.AbsoluteUri == Find(Customs)?.Url)
                {
                    customsCalls++;
                    var response = new HttpResponseMessage(customsStatus)
                    {
                        Content = new StringContent(customsBody, Encoding.UTF8, "text/html")
                    };
                    if (customsStatus == HttpStatusCode.TooManyRequests)
                        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(5));
                    return response;
                }
                if (request.RequestUri?.AbsoluteUri != Find(Migration)?.Url)
                    throw new InvalidOperationException("Unexpected publisher.");
                gazetteCalls++;
                return Reply("<p>22 Ekim 2014 Sayı : 29153</p><p>Karar Sayısı : 2014/6883</p><p>Geçici Koruma Yönetmeliği</p>");
            }));

            var transport = new OfficialTransport(http, new(root.FullName, clock), clock);
            var first = new SearchRequest(Customs, "*", 1, new());
            var second = first with { Page = 2 };
            var last = first with { Page = 3 };
            var dated = first with { Filters = new(From: "2026-02-12", To: "2026-02-12") };
            var corrupt = first with { Query = "2026/1" };
            var throttled = first with { Query = "2026/2" };
            var afterLimit = first with { Query = "2026/3" };
            var migration = new SearchRequest(Migration, "2014/6883", 1, new());
            var search = new PublicSearch(new(transport, clock), [first, second, last, dated, corrupt, throttled, afterLimit, migration], clock);

            var page1 = await Run(first);
            var page2 = await Run(second);
            var page3 = await Run(last);
            if (page1.Sources.Count != 10 || !page1.HasMore || page2.Sources.Count != 2 || page2.HasMore ||
                page3.Sources.Count != 0 || page3.HasMore || page3.Total != 12 ||
                page1.Sources.Select(row => row.Id).Intersect(page2.Sources.Select(row => row.Id)).Any())
                throw new InvalidOperationException("Publication page boundaries or totals changed.");

            var filtered = await Run(dated);
            if (filtered.Cached || filtered.Sources.Single().EsasNo != "2026/12" || filtered.Total != 1 ||
                !(await Run(first)).Cached || !(await Run(dated)).Cached || customsCalls != 4)
                throw new InvalidOperationException("Separate date filters shared a publication cache entry.");

            var batch = new PublicSearchBatch(search, clock, new(OfficialSource.ReadCatalog()));
            customsBody = "<h1>Yayımcı görünümü değişti</h1>";
            var malformed = await Batch(corrupt);
            AssertBatch(malformed, "source-changed");
            if (gazetteCalls != 1 || customsCalls != 5)
                throw new InvalidOperationException("Publisher markup failure prevented the later source or retried unexpectedly.");

            customsStatus = HttpStatusCode.TooManyRequests;
            AssertBatch(await Batch(throttled), "rate-limited");
            var held = await Batch(afterLimit);
            AssertBatch(held, "rate-limited");
            if (customsCalls != 6 || gazetteCalls != 1 ||
                !held.GetProperty("runs")[0].GetProperty("retryAt").TryGetDateTimeOffset(out var retryAt) ||
                retryAt <= clock.Now)
                throw new InvalidOperationException("Throttle did not isolate the publisher or preserve Retry-After.");

            Task<PublicSearchResult> Run(SearchRequest request)
            {
                clock.Now += RequestBudget.MinimumInterval;
                return search.Run(request, CancellationToken.None);
            }

            async Task<JsonElement> Batch(SearchRequest request)
            {
                clock.Now += RequestBudget.MinimumInterval;
                return JsonSerializer.SerializeToElement(
                    await batch.Run(new([request, migration], null, SearchBatchInput.NarrowMode), CancellationToken.None),
                    new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
        }
        finally
        {
            root.Delete(recursive: true);
        }

        static HttpResponseMessage Reply(string html) =>
            new(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, "text/html") };

        static void AssertBatch(JsonElement result, string expected)
        {
            var runs = result.GetProperty("runs");
            if (result.GetProperty("status").GetString() != "partial" ||
                runs[0].GetProperty("status").GetString() != expected ||
                runs[1].GetProperty("status").GetString() != "ok" ||
                runs[1].GetProperty("returned").GetInt32() != 1)
                throw new InvalidOperationException("An unsuccessful publisher stopped another source in the same batch.");
        }
    }

    private static async Task Check(string source, string query, string number, string html, string oldValue, string wrong,
        string date = "")
    {
        var root = Directory.CreateTempSubdirectory("hukuk-publications-");
        try
        {
            var clock = new ManualClock { Now = DateTimeOffset.UtcNow };
            var directory = Find(source)!;
            var markup = html;
            var authorized = 0;
            var calls = 0;
            using var http = new HttpClient(new StubHandler(request =>
            {
                if (request.RequestUri?.AbsoluteUri != directory.Url || request.Method != HttpMethod.Get ||
                    calls != authorized - 1)
                    throw new InvalidOperationException("Unexpected or unauthorized publication request.");
                calls++;
                return new(HttpStatusCode.OK) { Content = new StringContent(markup, Encoding.UTF8, "text/html") };
            }));
            var client = new PublicInstitutionPublicationSearch(new OfficialTransport(http, new(root.FullName, clock), clock), clock);
            var input = new SearchRequest(source, query, 1, date.Length == 0 ? new() : new(From: date, To: date));
            PublicInstitutionPublicationSearch.Validate(source, query, 1, input.Filters);

            var accepted = await Run(input);
            if (accepted.Documents is not [{ } row] || row.EsasNo != number || row.DecisionDate != date ||
                row.Details?["evidenceSha256"].Length != 64 || accepted.HasMore != false)
                throw new InvalidOperationException($"Wrong publication evidence for {source}.");
            var missing = await Run(input with { Query = "eşleşmeyen sentetik başlık" });
            if (missing.Documents.Count != 0 || missing.Total != 0)
                throw new InvalidOperationException($"Unrelated result for {source}.");
            if (date.Length > 0)
            {
                var excluded = await Run(input with { Filters = new(To: "2000-01-01") });
                if (excluded.Documents.Count != 0)
                    throw new InvalidOperationException($"Out-of-range result for {source}.");
            }
            Expect("unsupported-filter", () => PublicInstitutionPublicationSearch.Validate(source, query, 1, new(Court: "sentetik")));
            if (source == JudicialAssistance)
                Expect("unsupported-filter", () => PublicInstitutionPublicationSearch.Validate(source, query, 1, new(To: "2026-01-01")));
            markup = html.Replace(oldValue, wrong, StringComparison.Ordinal);
            try { await Run(input); }
            catch (ResearchFailure failure) when (failure.Code == "source-changed") { return; }
            throw new InvalidOperationException($"Malformed publisher response was accepted for {source}.");

            Task<SearchPage> Run(SearchRequest request)
            {
                clock.Now += RequestBudget.MinimumInterval;
                return client.Search(request, () => authorized++, CancellationToken.None);
            }
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
