using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class YokThesisChecks
{
    private const string Number = "258146";
    private const string RecordToken = "SyntheticRecordKey_X1";
    private const string ThesisToken = "SyntheticThesisKey_X2";
    private const string DownloadToken = "SyntheticDownloadKey_X3";
    private const string PermittedCard = "<div class='pdf-container'><a href='TezGoster?key=" + DownloadToken +
        "'><img src='image/pdfizinli.png'></a></div>";
    private const string Home = """<form action="SearchTez" method="post"><input name="neden"><input class="nevi-checkbox" value="8"><input class="nevi-checkbox" value="1"></form>""";
    private const string EmptyRecord = """
        <title>Ulusal Tez Merkezi | Arama Sonuçları</title>
        <div class="empty-result"><div class="warning-text"><p>Sonuç bulunamadı</p></div></div>
        """;
    private const string Record = """
        <title>Ulusal Tez Merkezi | Arama Sonuçları</title>
        <div id="results-body">
          <div class="result-card" data-index="0" data-kayitno="SyntheticRecordKey_X1" data-tezno="SyntheticThesisKey_X2"><div class="card-title">Örnek tez</div>
            <div class="card-info"><strong>Tez No:</strong> 258146</div>
          </div>
        </div>
        <div class="result-count-text">Arama sonucunda 1 kayıt bulundu.</div>
        <script>
          const referenceData = {"0":{"meta":{"title":"Örnek tez","year":"2010","yer":"Örnek Üniversitesi /",
            "type":"Yüksek Lisans","lang":"Türkçe","author":"Excluded Author","advisor":"Excluded Advisor"}},};
          doNotExecute();
        </script>
        """;
    private static readonly SearchRequest Request = new(YokThesisSearchClient.Source, Number, 1, new());

    internal static async Task Run(string root)
    {
        using var input = JsonDocument.Parse("""{"source":"yok-thesis","query":"258146"}""");
        if (SearchRequest.Parse(input.RootElement).Query != Number ||
            YokThesisSearchClient.IsSupportedQuery("00") || YokThesisSearchClient.IsSupportedQuery("12/99") ||
            YokThesisSearchClient.IsSupportedQuery("hukuk") || !YokThesisSearchClient.IsSupportedQuery("başlık: Örnek tez"))
            throw new InvalidOperationException("YÖK exact-number tool parameters changed.");

        var success = Path.Combine(root, "yok-thesis-flow");
        var (page, hits, authorized) = await RunFlow(success);
        var record = page.Documents.Single();
        var encoded = JsonSerializer.Serialize(record);
        if (record.KararNo != Number || record.Title != "Örnek tez" || record.Text.Length != 0 || record.Court.Length != 0 ||
            record.Details?["university"] != "Örnek Üniversitesi" || record.Details["publicationYear"] != "2010" ||
            record.Url != YokThesisSearchClient.Home.AbsoluteUri || hits != 3 || authorized != 3 ||
            encoded.Contains("Excluded", StringComparison.Ordinal) || record.Sha256.Length != 64)
            throw new InvalidOperationException("YÖK result projection, lazy script or request authorization changed.");

        var logs = Directory.GetFiles(Path.Combine(success, "network-journal"), "*.json");
        if (logs.Length != 3 || logs.Any(file => !SafeLog(File.ReadAllText(file))))
            throw new InvalidOperationException("YÖK journal captured query or session material.");

        var cacheStore = new PublicCacheStore(Path.Combine(success, "public-cache"));
        await cacheStore.Observe([PublicCacheRecord.From(record)], CancellationToken.None);
        var restartedCache = new PublicCacheStore(Path.Combine(success, "public-cache"));
        var cached = restartedCache.List(Number, CancellationToken.None).Records.Single();
        if (cached.Kind != "metadata" || cached.Source != YokThesisSearchClient.Source || cached.Court.Length != 0 ||
            cached.Sha256 != record.Sha256)
            throw new InvalidOperationException("YÖK künye was not preserved as non-court metadata in the public cache.");

        var empty = YokThesisMarkup.Read(Encoding.UTF8.GetBytes(EmptyRecord), Number, default);
        var titleQuery = YokThesisTitleQuery.Parse("BAŞLIK: örnek tez")!;
        var title = YokThesisMarkup.ReadTitle(Encoding.UTF8.GetBytes(Record), titleQuery, default);
        var partialTitle = YokThesisMarkup.ReadTitle(Encoding.UTF8.GetBytes(Record.Replace("sonucunda 1", "sonucunda 2", StringComparison.Ordinal)),
            titleQuery, default);
        if (empty.Documents.Count != 0 || empty.Total != 0 || title.Documents.Count != 1 ||
            title.Documents[0].Details?["proof"] != "official-yok-thesis-title-search" ||
            partialTitle.TotalKnown || partialTitle.IncompleteReason is null)
            throw new InvalidOperationException("YÖK empty and title result boundaries changed.");
        await Expect("source-changed", () => Task.FromResult(YokThesisMarkup.Read(
            Encoding.UTF8.GetBytes("<title>Ulusal Tez Merkezi | Arama Sonuçları</title><div id='results-body'></div>"), Number, default)));
        await Expect("source-changed", () => Task.FromResult(new OfficialFormSession(YokThesisSearchClient.Home,
            YokThesisSearchClient.Submit, new Uri("https://www.yok.gov.tr/"), YokThesisSearchClient.SessionCookie)));
        await Expect("redirect", () => RunFlow(Path.Combine(root, "yok-foreign-redirect"), location: "https://www.yok.gov.tr/"));
        await Expect("redirect", () => RunFlow(Path.Combine(root, "yok-query-redirect"), location: "tezSorguSonucYeni.jsp?session=hidden"));
        await Expect("source-changed", () => RunFlow(Path.Combine(root, "yok-missing-session"), cookie: false));
        await Expect("needs-review", () => RunFlow(Path.Combine(root, "yok-stage-approval"), limit: 2));
        await Expect("source-changed", () => Task.FromResult(YokThesisMarkup.Read(
            Encoding.UTF8.GetBytes(Record.Replace(Number, "258147", StringComparison.Ordinal)), Number, default)));
        await Expect("source-changed", () => Task.FromResult(YokThesisMarkup.Read(
            Encoding.UTF8.GetBytes(Record.Replace("Örnek tez</div>", "Yanlış başlık</div>", StringComparison.Ordinal)), Number, default)));
        await CheckSingleUseSession();
        await CheckSubmitCooldown(Path.Combine(root, "yok-submit-rate-limit"));
        await CheckDetailedForm();
        await CheckPdfCommand(Path.Combine(root, "yok-author-pdf"));
        Console.WriteLine("YÖK thesis OK · exact public künye and detailed filters · author-permitted local PDF · isolated 429 · private fields excluded");
    }

    private static async Task CheckPdfCommand(string root)
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        page.AddText("ORNEK TEZ", 14, new PdfPoint(30, 740), builder.AddStandard14Font(Standard14Font.Helvetica));
        var pdf = builder.Build();
        await Check("permitted", PermittedCard, pdf, expectedHits: 5);
        await Check("restricted", PermittedCard.Replace("pdfizinli", "pdfizinsiz"), pdf,
            expectedHits: 4, "thesis-pdf-unavailable");
        await Check("foreign", PermittedCard.Replace("TezGoster?", "https://example.org/TezGoster?"), pdf,
            expectedHits: 4, "thesis-pdf-unavailable");
        await Check("wrong-document", PermittedCard, "%PDF-wrong"u8.ToArray(),
            expectedHits: 5, "identity-unverified");

        async Task Check(string fixtureName, string card, byte[] bytes, int expectedHits, string? expectedCode = null)
        {
            var directory = Path.Combine(root, fixtureName);
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, "approved.pdf");
            var args = new[] { YokThesisPdfCommand.Command, "--state-directory", directory,
                "--approve-thesis", Number, "--approve-save", target };
            var clock = new ManualClock();
            using var fixture = new Fixture(clock, YokThesisSearchClient.ResultPage, true, card: card, pdf: bytes);
            using var http = new HttpClient(fixture);
            using var output = new StringWriter();
            using var errors = new StringWriter();
            var exit = await YokThesisPdfCommand.Run(args, http, clock, output, errors);
            if (fixture.Hits != expectedHits || Directory.GetFiles(Path.Combine(directory, "network-journal"), "*.json")
                .Any(path => !SafeLog(File.ReadAllText(path))))
                throw new InvalidOperationException("YÖK PDF route sent unexpected requests or journal fields.");
            if (expectedCode is not null)
            {
                using var error = JsonDocument.Parse(errors.ToString());
                if (exit != 2 || error.RootElement.GetProperty("code").GetString() != expectedCode || File.Exists(target))
                    throw new InvalidOperationException("Unverified YÖK PDF was saved.");
                return;
            }
            using var json = JsonDocument.Parse(output.ToString());
            if (exit != 0 || json.RootElement.GetProperty("pages").GetInt32() != 1 || !File.ReadAllBytes(target).SequenceEqual(bytes) ||
                output.ToString().Contains(DownloadToken, StringComparison.Ordinal))
                throw new InvalidOperationException("Permitted YÖK PDF was not saved to the approved path.");
            using var exists = new StringWriter();
            if (await YokThesisPdfCommand.Run(args, http, clock, TextWriter.Null, exists) != 2 ||
                fixture.Hits != expectedHits || !File.ReadAllBytes(target).SequenceEqual(bytes))
                throw new InvalidOperationException("YÖK PDF command overwrote an existing target or contacted the source again.");
        }
    }

    private static async Task CheckDetailedForm()
    {
        const string detailed = """
            <form name="GForm" action="SearchTez" method="post">
              <input name="islem" value="2"><input name="TezAd">
              <input name="yil1" type="number"><input name="yil2" type="number">
              <select name="Tur"><option value="1">Yüksek Lisans</option></select>
              <select name="Dil"><option value="1">Türkçe</option></select>
            </form>
            """;
        var query = YokThesisTitleQuery.Parse("başlık: Örnek tez | yıl: 2009-2011 | tür: yüksek lisans | dil: türkçe")!;
        if (YokThesisTitleQuery.Parse("başlık: Örnek tez | yıl: 2011-2009") is not null ||
            YokThesisTitleQuery.Parse("başlık: Örnek tez | dil: Türkçe | dil: İngilizce") is not null ||
            YokThesisTitleQuery.Parse("başlık: Örnek tez | yazar: Örnek kişi") is not null)
            throw new InvalidOperationException("Unsupported or conflicting YÖK filters were accepted.");
        YokThesisDetailedForm.Validate(Encoding.UTF8.GetBytes(detailed), query);
        using var content = YokThesisDetailedForm.Content(query);
        var post = await content.ReadAsStringAsync();
        if (!post.Contains("yil1=2009&yil2=2011", StringComparison.Ordinal) ||
            !post.Contains("Tur=1", StringComparison.Ordinal) || !post.Contains("Dil=1", StringComparison.Ordinal) ||
            !post.Contains("Enstitu=0", StringComparison.Ordinal))
            throw new InvalidOperationException("Detailed YÖK form lost publisher values.");
        var result = YokThesisMarkup.ReadTitle(Encoding.UTF8.GetBytes(Record), query, default);
        if (result.SearchScope != YokThesisSearchClient.DetailedTitleScope || result.Documents.Count != 1)
            throw new InvalidOperationException("Filtered YÖK title record was not verified.");
        await Expect("source-changed", () => Task.FromResult(YokThesisMarkup.ReadTitle(
            Encoding.UTF8.GetBytes(Record.Replace("2010", "2008", StringComparison.Ordinal)), query, default)));
        await Expect("source-changed", () =>
        {
            YokThesisDetailedForm.Validate(Encoding.UTF8.GetBytes(detailed.Replace("Türkçe", "İngilizce", StringComparison.Ordinal)), query);
            return Task.CompletedTask;
        });
    }

    private static async Task CheckSubmitCooldown(string root)
    {
        var clock = new ManualClock();
        var retryAfter = TimeSpan.FromMinutes(3);
        using var fixture = new Fixture(clock, YokThesisSearchClient.ResultPage, setCookie: true, retryAfter: retryAfter);
        using var http = new HttpClient(fixture);
        var transport = new OfficialTransport(http, new RequestBudget(root, clock), clock, new PublicNetworkJournal(root));
        var client = new YokThesisSearchClient(transport, clock);
        DateTimeOffset? retryAt = null;
        try
        {
            await client.Search(Request, () => { }, CancellationToken.None);
        }
        catch (ResearchFailure error) when (error.Code == "rate-limited")
        {
            retryAt = error.RetryAt;
        }
        if (retryAt != clock.GetUtcNow() + retryAfter || fixture.Hits != 2)
            throw new InvalidOperationException("YÖK did not stop before reading results after a 429.");

        var afterRestart = new RequestBudget(root, clock);
        using var otherSource = afterRestart.Acquire(OfficialBudgetHosts.Resolve(new Uri("https://www.mevzuat.gov.tr/")));
        try
        {
            using var unexpected = afterRestart.Acquire(OfficialBudgetHosts.YokThesis);
        }
        catch (ResearchFailure error) when (error.Code == "rate-limited" && error.RetryAt == retryAt && !error.CanWaitForSpacing)
        {
            return;
        }
        throw new InvalidOperationException("YÖK Retry-After did not survive a budget restart.");
    }

    private static async Task CheckSingleUseSession()
    {
        var session = new OfficialFormSession(YokThesisSearchClient.Home, YokThesisSearchClient.Submit,
            YokThesisSearchClient.Result, YokThesisSearchClient.SessionCookie);
        using var home = new HttpRequestMessage(HttpMethod.Get, YokThesisSearchClient.Home);
        using var submit = new HttpRequestMessage(HttpMethod.Post, YokThesisSearchClient.Submit);
        using var result = new HttpRequestMessage(HttpMethod.Get, YokThesisSearchClient.Result);
        using var unauthorized = new HttpRequestMessage(HttpMethod.Get, YokThesisSearchClient.Home);
        unauthorized.Headers.Add("Cookie", "Synthetic=caller-cookie");
        await Reject(unauthorized);
        await Reject(submit);

        session.Prepare(home);
        await Reject(home);
        using var start = new HttpResponseMessage(HttpStatusCode.OK);
        start.Headers.TryAddWithoutValidation("Set-Cookie", "JSESSIONID=ONE_SHOT; Path=/UlusalTezMerkezi; Secure; HttpOnly");
        session.Receive(home, start);
        await Reject(result);

        session.Prepare(submit);
        using var duplicateSubmit = new HttpRequestMessage(HttpMethod.Post, YokThesisSearchClient.Submit);
        await Reject(duplicateSubmit);
        using var redirect = new HttpResponseMessage(HttpStatusCode.Found);
        redirect.Headers.Location = YokThesisSearchClient.Result;
        if (!session.ApprovesResultRedirect(submit, redirect))
            throw new InvalidOperationException("YÖK did not authorize its exact result navigation.");

        session.Prepare(result);
        using var duplicateResult = new HttpRequestMessage(HttpMethod.Get, YokThesisSearchClient.Result);
        await Reject(duplicateResult);

        Task Reject(HttpRequestMessage request) => Expect("source-changed", () =>
        {
            session.Prepare(request);
            return Task.CompletedTask;
        });
    }

    private static bool SafeLog(string text)
    {
        using var document = JsonDocument.Parse(text);
        var fields = document.RootElement.EnumerateObject().Select(item => item.Name).Order(StringComparer.Ordinal);
        return fields.SequenceEqual(["host", "httpStatus", "method", "outcome", "timestampUtc"]);
    }

    private static async Task<(SearchPage Page, int Hits, int Authorized)> RunFlow(string root,
        string location = "tezSorguSonucYeni.jsp", bool cookie = true, int limit = 3)
    {
        var clock = new ManualClock();
        using var fixtures = new Fixture(clock, location, cookie);
        using var http = new HttpClient(fixtures);
        var transport = new OfficialTransport(http, new RequestBudget(root, clock), clock, new PublicNetworkJournal(root));
        var authorized = 0;
        try
        {
            var page = await new YokThesisSearchClient(transport, clock).Search(Request, () =>
            {
                if (++authorized > limit)
                    throw new ResearchFailure("needs-review", "Synthetic approval expired");
            }, CancellationToken.None);
            return (page, fixtures.Hits, authorized);
        }
        catch (ResearchFailure error) when (error.Code == "needs-review")
        {
            if (fixtures.Hits != limit)
                throw new InvalidOperationException("A YÖK follow-up reached the transport after approval failed.", error);
            throw;
        }
    }

    private static async Task Expect(string code, Func<Task> run)
    {
        try { await run(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"YÖK expected {code}.");
    }

    private sealed class Fixture(ManualClock clock, string location, bool setCookie, TimeSpan? retryAfter = null,
        string? card = null, byte[]? pdf = null) : HttpMessageHandler
    {
        private const string Cookie = "JSESSIONID=TestSession_7";
        internal int Hits { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            clock.Now += RequestBudget.MinimumInterval + TimeSpan.FromMilliseconds(1);
            var cookie = request.Headers.TryGetValues("Cookie", out var headers) ? headers.Single() : "";
            switch (++Hits)
            {
                case 1 when request.RequestUri == YokThesisSearchClient.Home && request.Method == HttpMethod.Get && cookie.Length == 0:
                    var home = Html(Home);
                    if (setCookie)
                        home.Headers.TryAddWithoutValidation("Set-Cookie", Cookie + "; Path=/UlusalTezMerkezi; Secure; HttpOnly");
                    return home;
                case 2 when request.RequestUri == YokThesisSearchClient.Submit && request.Method == HttpMethod.Post && cookie == Cookie:
                    var query = await request.Content!.ReadAsStringAsync(cancellation);
                    if (!query.Contains("nevi=8", StringComparison.Ordinal) || !query.Contains("neden=" + Number, StringComparison.Ordinal))
                        throw new InvalidOperationException("Wrong exact YÖK form selection.");
                    if (retryAfter is { } interval)
                    {
                        var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                        limited.Headers.RetryAfter = new RetryConditionHeaderValue(interval);
                        return limited;
                    }
                    var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                    redirect.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
                    return redirect;
                case 3 when request.RequestUri == YokThesisSearchClient.Result && request.Method == HttpMethod.Get && cookie == Cookie:
                    return Html(Record);
                case 4 when card is not null && request.RequestUri == new Uri(YokThesisSearchClient.Home,
                    "getTezPdf.jsp?kayitNo=" + RecordToken + "&tezNo=" + ThesisToken) && request.Method == HttpMethod.Get && cookie == Cookie:
                    return Html(card);
                case 5 when pdf is not null && request.RequestUri == new Uri(YokThesisSearchClient.Home,
                    "TezGoster?key=" + DownloadToken) && request.Method == HttpMethod.Get && cookie == Cookie:
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(pdf)
                        {
                            Headers = { ContentType = new MediaTypeHeaderValue("application/pdf") }
                        }
                    };
                default:
                    throw new InvalidOperationException("Unexpected YÖK request or cookie forwarding.");
            }
        }

        private static HttpResponseMessage Html(string value) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(value, Encoding.UTF8, "text/html")
        };
    }
}
