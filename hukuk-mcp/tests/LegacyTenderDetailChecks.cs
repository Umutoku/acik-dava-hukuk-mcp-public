using System.Net;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class LegacyTenderDetailChecks
{
    private const string Registration = "2026/123456";
    private const string Fixture = """
        <!doctype html><meta charset="utf-8"><title>EKAP - Bir Bakışta İhale</title>
        <table>
          <tr><th>İhale Kayıt No</th><td>2026/123456<span>e-ihale</span></td></tr>
          <tr><th>İhale Adı</th><td>Örnek kamu alımı</td></tr>
          <tr><th>İhale Türü - Usulü</th><td>Hizmet - Açık</td></tr>
          <tr><th>İhale Onay Tarihi</th><td>12.11.2026</td></tr>
          <tr><th>İhale Branş Kodları (OKAS)</th><td>60170000</td></tr>
        </table>
        <table>
          <tr><th>İhaleyi Yapan İdare Adı</th><td>Örnek İdare</td></tr>
          <tr><th>İdarenin İli</th><td>SAMSUN</td></tr>
        </table>
        <section><h2>Ön İlan</h2><span>14.11.2026</span><h2>İhale İlanı</h2>
          <a id="ucBirBakistaIhale_dataListIlanTarihleri_ctl00_lnkbuttonIlan">18.11.2026</a>
        </section>
        """;

    internal static async Task Run()
    {
        var authority = new string('A', 64);
        var tender = new string('b', 64);
        var input = $"{Registration} | {authority} | {tender}";
        var publisherIdWithDigits = authority[..22] + "5135106730" + authority[32..];
        var structuredQuery = $"{Registration} | {publisherIdWithDigits} | {tender}";
        var arguments = JsonSerializer.SerializeToElement(new { source = ProcurementSources.TenderDetail, query = structuredQuery });
        if (SearchRequest.IsPublicQuery(structuredQuery) || SearchRequest.Parse(arguments).Query != structuredQuery)
            throw new InvalidOperationException("The typed public locator must accept digits within an opaque publisher id.");
        var locator = LegacyTenderLocator.Parse(input) ?? throw new InvalidOperationException("The official identifiers were rejected.");
        var expectedUri = $"{LegacyTenderLocator.DetailPage}?IdareId={authority.ToLowerInvariant()}&IhaleId={tender}";
        if (locator.Address.AbsoluteUri != expectedUri || LegacyTenderLocator.Parse(input + "&over=1") is not null ||
            LegacyTenderLocator.Parse($"{Registration}|example.invalid|{tender}") is not null ||
            LegacyTenderLocator.Parse(locator.Address.AbsoluteUri) is not null)
            throw new InvalidOperationException("A legacy locator must construct the fixed official URL only from an exact IKN and two opaque identifiers.");

        var record = await Read(Fixture, locator);
        if (record.EsasNo != Registration || record.Title != "Örnek kamu alımı" || record.DecisionDate.Length != 0 ||
            record.State != "metadata" || record.Url != expectedUri || record.Details is not { } details ||
            details["tenderApprovalDate"] != "2026-11-12" || details["okas"] != "60170000" ||
            details["initialNoticeDates"] != "2026-11-18" || details.ContainsKey("noticeDate") ||
            record.NextAction is not { Tool: LocalSearchRequest.Tool } action ||
            LocalSearchRequest.Parse(action.Arguments).SourceLabel != "Kamu İhale Bülteni 2026-11-18")
            throw new InvalidOperationException("Legacy tender evidence and the limits of that evidence must match the published summary.");

        await ExpectChanged(Fixture.Replace(Registration, "2026/789000", StringComparison.Ordinal), locator);
        await ExpectChanged(Fixture.Replace("12.11.2026", "31.02.2026", StringComparison.Ordinal), locator);
        await ExpectChanged("<html><title>EKAP - Bir Bakışta İhale</title></html>", locator);
        await ExpectChanged(Fixture + "<table><tr><th>İhale Kayıt No</th><td>2026/789000</td></tr></table>", locator);

        using var handler = new DetailHandler(expectedUri);
        using var http = new HttpClient(handler);
        var directory = Directory.CreateTempSubdirectory("ekap-legacy-detail-");
        try
        {
            var clock = TimeProvider.System;
            var transport = new OfficialTransport(http, new(directory.FullName, clock), clock);
            var client = new ProcurementSearchClient(transport, clock);
            var approvals = 0;
            var result = await client.Search(new(ProcurementSources.TenderDetail, input, 1, new()), () => approvals++, CancellationToken.None);
            if (result.Documents.Single().EsasNo != Registration || approvals != 1 || handler.Calls != 1)
                throw new InvalidOperationException("Opening an approved legacy detail must make exactly one official GET.");
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("EKAP legacy detail OK · exact IKN and fixed opaque identifiers · proof fields only · changed-source isolation");
    }

    private static Task<SearchDocument> Read(string html, LegacyTenderLocator locator) =>
        LegacyTenderDetailReader.Read(Encoding.UTF8.GetBytes(html), locator, DateTimeOffset.UnixEpoch, CancellationToken.None);

    private static async Task ExpectChanged(string html, LegacyTenderLocator locator)
    {
        try { _ = await Read(html, locator); }
        catch (ResearchFailure error) when (error.Code == "source-changed") { return; }
        throw new InvalidOperationException("Changed legacy tender evidence was accepted.");
    }

    private sealed class DetailHandler(string expectedUri) : HttpMessageHandler
    {
        internal int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (request.Method != HttpMethod.Get || request.RequestUri?.AbsoluteUri != expectedUri)
                throw new InvalidOperationException("An unexpected legacy tender request was constructed.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Fixture, Encoding.UTF8, ProcurementSources.Html)
            });
        }
    }
}
