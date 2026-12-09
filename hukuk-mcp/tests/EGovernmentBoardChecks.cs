using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class EGovernmentBoardChecks
{
    private const string Decision = "2026/UM.IV-2866";
    private const string Query = "edevlet: " + Decision;
    private const string OrdinaryCookie = "TURKIYESESSIONID=FixtureSession_1";
    private const string Excluded = "ExcludedApplicant";
    private const string Nonce = "FixtureNonce_1";
    private const string Home = """
        <meta charset="utf-8"><section class="serviceContainer">
        <form action="/kik-kurul-karar-sorgula?submit" method="post">
        <input name="kararNo" type="text"><select name="kararYili"><option value="2026">2026</option></select>
        <input name="token" type="hidden" value="FixtureNonce_1"></form></section>
        """;
    private const string Result = """
        <meta charset="utf-8"><section class="serviceContainer">
        <table class="resultTable" summary="Karar Bilgileri"><thead><tr><th>Karar No</th>
        <th>Karar Tarihi</th><th>İdare</th><th>Başvuru Sahibi</th><th>İhale</th><th>Detay</th></tr></thead>
        <tbody><tr><td>2026/UM.IV-2866</td><td>18/11/2026</td><td>Örnek İdare</td>
        <td>ExcludedApplicant</td><td>ExcludedSubject</td><td><a href="?index=0&amp;fileDownload=">İndir</a></td></tr></tbody>
        </table></section>
        """;

    internal static async Task Run(string root)
    {
        using var input = JsonDocument.Parse("""{"source":"kik-decisions","query":"edevlet: 2026/UM.IV-2866"}""");
        if (SearchRequest.Parse(input.RootElement).Query != Query ||
            EGovernmentBoardClient.Decision(Query.ToLowerInvariant()) != Decision ||
            EGovernmentBoardClient.Decision(Query + "&index=0") is not null)
            throw new InvalidOperationException("The e-government board query must use an exact public decision number.");

        var path = Path.Combine(root, "accepted");
        var result = await Search(path, expectedHits: 2);
        var record = result.Documents.Single();
        var projection = JsonSerializer.Serialize(record);
        if (record.KararNo != Decision || record.DecisionDate != "2026-11-18" || record.Sha256.Length != 64 ||
            record.Url != ProcurementSources.EGovernmentBoardPortal || record.Text.Length != 0 || record.EsasNo.Length != 0 ||
            record.Details?["publisherRoute"] != "e-devlet" || projection.Contains(Excluded, StringComparison.Ordinal) ||
            projection.Contains("fileDownload", StringComparison.Ordinal))
            throw new InvalidOperationException("Unexpected official board künye or applicant data projection.");
        var logs = Directory.GetFiles(Path.Combine(path, "network-journal"), "*.json");
        if (logs.Length != 2 || logs.Select(File.ReadAllText).Any(log => log.Contains(Nonce, StringComparison.Ordinal) ||
            log.Contains(Decision, StringComparison.Ordinal) || log.Contains(OrdinaryCookie, StringComparison.Ordinal)))
            throw new InvalidOperationException("The journal exposed board query or session material.");

        await Expect("blocked", () => Search(Path.Combine(root, "captcha"), expectedHits: 1,
            start: Home.Replace("</form>", "<div class='g-recaptcha'></div></form>", StringComparison.Ordinal)));
        await Expect("source-changed", () => Search(Path.Combine(root, "foreign-form"), expectedHits: 1,
            start: Home.Replace("/kik-kurul-karar-sorgula", "https://other.example/kik-kurul-karar-sorgula", StringComparison.Ordinal)));
        await Expect("source-changed", () => Search(Path.Combine(root, "wrong-decision"), expectedHits: 2,
            body: Result.Replace(Decision, "2026/UM.IV-2867", StringComparison.Ordinal)));
        await Expect("source-changed", () => Search(Path.Combine(root, "empty-result-container"), expectedHits: 2,
            body: "<section class='serviceContainer'><div class='resultContainer'></div></section>"));
        await Expect("source-changed", () => Search(Path.Combine(root, "hidden-no-record-message"), expectedHits: 2,
            body: "<section class='serviceContainer'><div hidden>Sorgulamanız için kayıt bulunamamıştır!</div></section>"));
        await Expect("source-changed", () => Search(Path.Combine(root, "hidden-result-table"), expectedHits: 2,
            body: Result.Replace("<table class=", "<table hidden class=", StringComparison.Ordinal)));
        await Expect("rate-limited", () => Search(Path.Combine(root, "retry-after"), expectedHits: 2, rateLimited: true));
        await Expect("redirect", () => Search(Path.Combine(root, "unexpected-redirect"), expectedHits: 2, redirected: true));
        Console.WriteLine("e-Devlet board OK · exact public künye · applicant excluded · strict origin and CAPTCHA/429 protection");
    }

    private static async Task<SearchPage> Search(string root, int expectedHits, string start = Home, string body = Result,
        bool rateLimited = false, bool redirected = false)
    {
        var clock = new ManualClock();
        using var handler = new Fixture(clock, start, body, rateLimited, redirected);
        using var http = new HttpClient(handler);
        var client = new ProcurementSearchClient(new OfficialTransport(http, new RequestBudget(root, clock), clock, new(root)), clock);
        var request = new SearchRequest(ProcurementSources.Decisions, Query, 1, new());
        var approved = 0;
        try { return await client.Search(request, () => approved++, CancellationToken.None); }
        finally
        {
            if (handler.Hits != expectedHits || approved != expectedHits)
                throw new InvalidOperationException("Unexpected number of authorized board requests.");
        }
    }

    private static async Task Expect(string code, Func<Task> action)
    {
        try { await action(); }
        catch (ResearchFailure error) when (error.Code == code && (code != "rate-limited" || error.RetryAt is not null)) { return; }
        throw new InvalidOperationException($"Expected board failure {code}.");
    }

    private sealed class Fixture(ManualClock clock, string start, string body, bool rateLimited, bool redirected) : HttpMessageHandler
    {
        internal int Hits { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, CancellationToken cancellationToken)
        {
            Hits++;
            clock.Now += RequestBudget.IntervalFor(ProcurementSources.EGovernmentHost) + TimeSpan.FromMilliseconds(1);
            var cookie = message.Headers.TryGetValues("Cookie", out var values) ? values.Single() : "";
            if (Hits == 1 && message.Method == HttpMethod.Get && cookie.Length == 0 &&
                message.RequestUri?.AbsoluteUri == ProcurementSources.EGovernmentBoardPortal)
            {
                var response = Html(start);
                response.Headers.TryAddWithoutValidation("Set-Cookie", OrdinaryCookie + "; Path=/; Secure; HttpOnly");
                response.Headers.TryAddWithoutValidation("Set-Cookie", "OtherCookie=NotForwarded; Path=/; Secure");
                return response;
            }
            if (Hits != 2 || message.Method != HttpMethod.Post || cookie != OrdinaryCookie ||
                message.RequestUri?.AbsoluteUri != ProcurementSources.EGovernmentBoardPortal + "?submit" ||
                message.Headers.Referrer?.AbsoluteUri != ProcurementSources.EGovernmentBoardPortal)
                throw new InvalidOperationException("An unexpected request was sent for an anonymous board search.");
            var form = await message.Content!.ReadAsStringAsync(cancellationToken);
            if (!form.Contains("kararNo=" + Uri.EscapeDataString(Decision), StringComparison.Ordinal) ||
                !form.Contains("kararYili=2026", StringComparison.Ordinal) || !form.Contains("token=" + Nonce, StringComparison.Ordinal))
                throw new InvalidOperationException("The board search did not submit the approved decision or anonymous nonce.");
            if (rateLimited)
                return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                    { Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(2)) } };
            if (redirected)
                return new HttpResponseMessage(HttpStatusCode.Found)
                    { Headers = { Location = new Uri("https://other.example/") } };
            return Html(body);
        }

        private static HttpResponseMessage Html(string markup) => new(HttpStatusCode.OK)
            { Content = new StringContent(markup, Encoding.UTF8, "text/html") };
    }
}
