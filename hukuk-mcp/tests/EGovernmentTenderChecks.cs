using System.Net;
using System.Text;
using AcikDava.HukukMcp;

internal static class EGovernmentTenderChecks
{
    private const string Registration = "2023/22977";
    private const string Query = "edevlet: " + Registration;
    private const string Document = """
        <!doctype html><meta charset="utf-8">
        <ol class="progressMeter"><li class="current">İhale Detayı</li></ol>
        <section class="serviceContainer"><dl class="compact">
        <dt>İhale Adı</dt><dd>Örnek ihale</dd><dt>İhale Kayıt No</dt><dd>2023/22977</dd>
        <dt>İhaleyi Yapan İdare</dt><dd>Örnek üniversite</dd>
        <dt>İhale Tarih Saati</dt><dd>01/03/2023 10:00</dd>
        <dt>İhale Durumu</dt><dd>İhale İptal Edilmiş</dd></dl>
        <table class="resultTable" summary="İlan Bilgileri"><thead><tr>
        <th>Bülten Sayfa No</th><th>Bülten Sayı</th><th>İlan Başlığı</th>
        <th>İlan Bilgisi</th><th>İlan Tarihi</th><th>İlan Tipi</th></tr></thead><tbody>
        <tr><td>4</td><td>1</td><td>Ön ilan örneği</td><td>Detaylı Bilgi</td><td>11/01/2023</td><td>Ön İlan</td></tr>
        <tr><td>9</td><td>1</td><td>İptal ilanı örneği</td><td>Detaylı Bilgi</td><td>03/03/2023</td><td>İptal İlanı</td></tr>
        </tbody></table></section>
        """;

    internal static async Task Run(string path)
    {
        if (EGovernmentTenderClient.Registration(Query) != Registration ||
            EGovernmentTenderClient.Registration(Query + "&index=0") is not null ||
            EGovernmentTenderClient.Registration("https://example.test/" + Registration) is not null)
            throw new InvalidOperationException("The e-government query did not constrain the request to an exact registration.");

        var clock = new ManualClock();
        using var handler = new DetailResponse();
        using var http = new HttpClient(handler);
        var client = new ProcurementSearchClient(new OfficialTransport(http, new RequestBudget(path, clock), clock), clock);
        var request = new SearchRequest(ProcurementSources.Tenders, Query, 1, new());
        var authorized = 0;
        var result = await client.Search(request, () => authorized++, CancellationToken.None);
        if (authorized != 1 || result.Documents is not [var preliminary, var cancellation] ||
            preliminary.Details?["noticeType"] != "Ön İlan" || preliminary.Details?["bulletinPage"] != "4" ||
            preliminary.DecisionDate != "2023-01-11" || preliminary.EsasNo != Registration ||
            preliminary.Sha256.Length != 64 || preliminary.Text.Length != 0 ||
            cancellation.Details?["noticeType"] != "İptal İlanı" || cancellation.DecisionDate != "2023-03-03" ||
            preliminary.NextAction is not { Tool: LocalSearchRequest.Tool, ApprovalFlag: LocalSearchRequest.PublicManifestFlag } first ||
            cancellation.NextAction is not { } last ||
            LocalSearchRequest.Parse(first.Arguments) is not { Query: Registration, Mode: LocalSearchRequest.Exact,
                SourceLabel: "Kamu İhale Bülteni 2023-01-11", Sha256: null } ||
            LocalSearchRequest.Parse(last.Arguments).SourceLabel != "Kamu İhale Bülteni 2023-03-03")
            throw new InvalidOperationException("The official notice chronology or its evidence was lost.");

        foreach (var modified in new[] { Document.Replace(Registration, "2023/22978"),
            Document.Replace("İlan Tipi", "Tip"), Document.Replace("11/01/2023", "99/01/2023") })
        {
            try
            {
                EGovernmentTenderReader.Read(Encoding.UTF8.GetBytes(modified), request.Source, Registration, "", clock.GetUtcNow(), CancellationToken.None);
                throw new InvalidOperationException("Unexpected or mismatched tender markup was accepted.");
            }
            catch (ResearchFailure error) when (error.Code == "source-changed") { }
        }
    }

    private sealed class DetailResponse : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method != HttpMethod.Get || request.RequestUri?.AbsoluteUri !=
                ProcurementSources.EGovernmentTenderPortal + "?asama=detay&kayitNo=" + Registration ||
                request.Headers.Contains("Cookie"))
                throw new InvalidOperationException("An unapproved e-government request was sent.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent(Document, Encoding.UTF8, "text/html") });
        }
    }
}
