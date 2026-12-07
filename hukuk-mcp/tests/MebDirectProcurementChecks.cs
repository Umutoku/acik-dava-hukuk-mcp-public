using System.Net;
using System.Text;
using AcikDava.HukukMcp;

internal static class MebDirectProcurementChecks
{
    private const string AnnouncementDtn = "26DT1643852";
    private const string ResultDtn = "22DT1219825";
    private const string Article = """
        <section class="article"><div class="info-item"><span>Güncelleme : 29.08.2026 10:00</span></div>
        <div class="info-item"><span>Yayın : 28.08.2026 16:29</span></div>
        <div class="article-detay"><p>DOĞRUDAN TEMİN DUYURUSU</p><table>
        <tr><td>Doğrudan Temin Numarası</td><td>26DT1643852</td></tr>
        <tr><td>Doğrudan Temin Türü</td><td>Mal</td></tr>
        <tr><td>İşin Adı</td><td>Örnek Mal Alımı</td></tr>
        <tr><td>Doğrudan Temin Kapsamı</td><td>4734 Kapsamında</td></tr>
        <tr><td>Doğrudan Temin Maddesi</td><td>22-d</td></tr>
        <tr><td>Fiyat Teklifinin Verileceği Son Tarih</td><td>31.08.2026 09:00</td></tr>
        <tr><td>İdarenin İletişim Bilgisi</td><td>555 222 1100</td></tr>
        </table></div></section>
        """;

    internal static async Task Run()
    {
        var observed = new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
        var result = Article.Replace(AnnouncementDtn, ResultDtn, StringComparison.Ordinal)
            .Replace("DOĞRUDAN TEMİN DUYURUSU", "DOĞRUDAN TEMİN SONUÇ DUYURUSU", StringComparison.Ordinal)
            .Replace("28.08.2026 16:29", "23.11.2022 12:00", StringComparison.Ordinal)
            .Replace("Fiyat Teklifinin Verileceği Son Tarih", "Kesinleşen İhale Kararı Tarih /Saat", StringComparison.Ordinal)
            .Replace("31.08.2026 09:00", "18/11/2022", StringComparison.Ordinal)
            .Replace("İdarenin İletişim Bilgisi", "Alım Yapılan Gerçek/Tüzel Kişiler ADI SOYADI/TİCARET UNVANI", StringComparison.Ordinal);
        var response = MebDirectProcurementReader.Read(Encoding.UTF8.GetBytes(result), new(ResultDtn,
            MebDirectProcurementClient.ResultAnnouncement, new("https://" + ProcurementSources.DiyarbakirMebHost + "/www/test")), observed);
        if (response.DecisionDate != "2022-11-18" || response.KararNo != ResultDtn || response.Details is not { Count: 7 } details ||
            details["noticeType"] != "result-announcement" || details["publicationDate"] != "2022-11-23" ||
            details.Values.Any(value => value.Contains("555", StringComparison.Ordinal)))
            throw new InvalidOperationException("Result decision and publication dates must remain separate with allowlisted metadata.");

        using var handler = new Stub(Article);
        using var http = new HttpClient(handler);
        var temporary = Directory.CreateTempSubdirectory();
        try
        {
            var clock = new FixedClock(observed);
            var client = new ProcurementSearchClient(new OfficialTransport(http, new RequestBudget(temporary.FullName, clock), clock), clock);
            var authorizations = 0;
            var output = await client.Search(new(ProcurementSources.MebNotice, AnnouncementDtn, 1, new()),
                () => authorizations++, CancellationToken.None);
            var doc = output.Documents.Single();
            if (doc.DecisionDate.Length != 0 || doc.Title != "Örnek Mal Alımı" || doc.KararNo != AnnouncementDtn || authorizations != 1 ||
                doc.Details is not { } proof || proof["publicationDate"] != "2026-08-28" ||
                proof["submissionDeadlineLocal"] != "2026-08-31T09:00" || proof["noticeType"] != "announcement")
                throw new InvalidOperationException("Announcement identity, date or approval drifted.");

            await Reject("needs-review", () => client.Search(new(ProcurementSources.MebNotice, "26DT1", 1, new()),
                () => authorizations++, CancellationToken.None));
            if (handler.Calls != 1 || authorizations != 1)
                throw new InvalidOperationException("An unlisted issue must not trigger a network request or consume approval.");
        }
        finally { temporary.Delete(recursive: true); }

        await Reject("source-changed", () => ParseChanged(Article.Replace(AnnouncementDtn, ResultDtn, StringComparison.Ordinal)));
        await Reject("source-changed", () => ParseChanged(Article.Replace("DOĞRUDAN TEMİN DUYURUSU", "DOĞRUDAN TEMİN SONUÇ DUYURUSU", StringComparison.Ordinal)));
        await Reject("source-changed", () => ParseChanged(Article.Replace("31.08.2026 09:00", "31.20.2026 09:00", StringComparison.Ordinal)));
        Console.WriteLine("MEB direct procurement OK · exact DTN and publisher notice kind · publication and decision date separation · private fields omitted");

        Task ParseChanged(string html)
        {
            MebDirectProcurementReader.Read(Encoding.UTF8.GetBytes(html), new(AnnouncementDtn,
                MebDirectProcurementClient.Announcement, new("https://" + ProcurementSources.DiyarbakirMebHost + "/www/test")), observed);
            return Task.CompletedTask;
        }
    }

    private static async Task Reject(string code, Func<Task> test)
    {
        try { await test(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected MEB procurement error {code}.");
    }

    private sealed class FixedClock(DateTimeOffset instant) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instant;
    }

    private sealed class Stub(string source) : HttpMessageHandler
    {
        internal int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(source, Encoding.UTF8, "text/html") });
        }
    }
}
