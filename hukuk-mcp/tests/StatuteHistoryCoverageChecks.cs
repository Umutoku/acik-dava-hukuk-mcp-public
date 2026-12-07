using System.Net;
using System.Text;
using AcikDava.HukukMcp;

internal static class StatuteHistoryCoverageChecks
{
    internal static async Task Run()
    {
        var clock = TimeProvider.System;
        var directory = Path.Combine(Path.GetTempPath(), "history-bounds-" + Guid.NewGuid().ToString("N"));
        using var http = new HttpClient(new UnusedNetwork());
        var provider = new StatuteHistoryClient(new OfficialTransport(http, new RequestBudget(directory, clock), clock), clock);
        await ExpectReview(provider, "6100 madde 43", "2024-06-02");
        await ExpectReview(provider, "6100 madde 317", "2020-07-29");
        await ExpectReview(provider, "6100 madde 44", "2011-09-30");
        await ExpectReview(provider, "6100 madde 45", "2024-06-01");
        if (Directory.Exists(directory)) throw new InvalidOperationException("Unsupported history reached the network budget");
        await CheckChainWithoutGazettePdf(clock);
    }

    private static async Task CheckChainWithoutGazettePdf(TimeProvider clock)
    {
        var directory = Directory.CreateTempSubdirectory("history-chain-");
        try
        {
            using var http = new HttpClient(new GazetteFixture());
            var provider = new StatuteHistoryClient(new OfficialTransport(http, new RequestBudget(directory.FullName, clock), clock), clock);
            var query = new SearchRequest(LegislativeSources.Chain, "6100 madde 317", 1, new());
            var result = await provider.Search(query, () => { }, CancellationToken.None);
            var change = result.Documents.Last().Details!;
            if (result.Documents.Count != 2 || string.IsNullOrEmpty(result.IncompleteReason) ||
                change.GetValueOrDefault("gazetteVerificationError") != "blocked" ||
                !change.ContainsKey("gazetteRetryAt") || change.ContainsKey("gazettePdfEvidenceUrl") ||
                change.GetValueOrDefault("textProvenance") != "official-amendment-extract")
                throw new InvalidOperationException("The history chain lost its verified excerpts after a Gazette error.");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task ExpectReview(StatuteHistoryClient provider, string query, string date)
    {
        try
        {
            var request = new SearchRequest(LegislativeSources.History, query, 1, new SearchFilters(EffectiveOn: date));
            await provider.Search(request, () => throw new InvalidOperationException("Unsupported history consumed approval"),
                CancellationToken.None);
        }
        catch (ResearchFailure failure) when (failure.Code == "needs-review") { return; }
        throw new InvalidOperationException("Expected a historical coverage boundary.");
    }

    private sealed class UnusedNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Unsupported history accessed the network");
    }

    private sealed class GazetteFixture : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            const string original = """
                <p>4 Şubat 2011 Resmî Gazete Sayı : 27836</p>
                <p>Kanun No. 6100 Kabul Tarihi: 12/1/2011</p>
                <p>MADDE 317- (2) Cevap süresi, dava dilekçesinin yerel testte davalıya, bir defaya mahsus bildirim örneğidir.
                Verilen karar taraflara derhâl bildirilir.</p>
                <p>MADDE 451- Bu Kanun 1/10/2011 tarihinde yürürlüğe girer.</p>
                """;
            const string amendment = """
                <p>Kanun No. 7251 Kabul Tarihi: 22/7/2020</p>
                <p>MADDE 31- 317 nci maddesinin ikinci fıkrasında yer alan “davalıya, bir defaya mahsus”
                ibaresi “davalıya, cevap süresinin bitiminden itibaren işlemeye başlamak, bir defaya mahsus olmak” şeklinde değiştirilmiştir.</p>
                <p>MADDE 63- Diğer hükümleri yayımı tarihinde yürürlüğe girer.</p>
                """;
            var reply = request.RequestUri!.AbsolutePath switch
            {
                "/eskiler/2011/02/20110204-2.htm" => Html(original),
                "/KKBSPublicFile/D27/Y3/T2/KanunMetni/989acdac-0135-4f4f-94e1-7983607a2aeb.html" => Html(amendment),
                "/eskiler/2020/07/20200728.pdf" => new HttpResponseMessage(HttpStatusCode.Forbidden),
                _ => throw new InvalidOperationException("Unexpected historical fixture destination.")
            };
            return Task.FromResult(reply);
        }

        private static HttpResponseMessage Html(string value) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(value, Encoding.UTF8, "text/html")
        };
    }
}
