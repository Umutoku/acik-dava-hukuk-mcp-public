using System.Net;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class CourtPortalChecks
{
    internal static async Task Run(string directory, ManualClock clock)
    {
        var handler = new StubHandler(message =>
        {
            if (message.Method != HttpMethod.Post || message.RequestUri?.AbsoluteUri != CourtPortalSearchClient.AymEndpoint)
                throw new Exception("Unexpected direct court endpoint.");
            using var payload = JsonDocument.Parse(message.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            var category = payload.RootElement.GetProperty("kararTipi").GetString();
            var json = category switch
            {
                "NormDenetimi" => """
                    {"total":2,"data":[{"kararTipi":"NormDenetimi","id":"20ff43d6-2805-4044-9bfd-4012b5823b49",
                     "esasNo":"2025/237","kararNo":"2026/130","kararTarihi":"2026-06-04"},
                     {"kararTipi":"NormDenetimi","id":"8f672f12-b3a0-4dc7-ae3e-7f9153799806",
                     "esasNo":"2025/238","kararNo":"2026/131","kararTarihi":"2026-06-04","gizlilik":true}]}
                    """,
                "BireyselBasvuru" => """
                    {"total":2,"data":[{"kararTipi":"BireyselBasvuru","id":"4cec3bd7-ce7d-4e73-81e3-dd26e286742c",
                     "basvuruNo":"2021/833","kararTarihi":"2026-05-06","gizlilik":false},
                     {"kararTipi":"BireyselBasvuru","id":"20ff43d6-2805-4044-9bfd-4012b5823b49",
                     "basvuruNo":"2021/834","kararTarihi":"2026-05-06","gizlilik":true}]}
                    """,
                _ => throw new Exception("Unexpected AYM category.")
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(directory, clock), clock);
        var client = new OfficialSearchClient(transport, clock);
        var norm = new SearchRequest("aym-norm", "mülkiyet", 1, new());
        var bb = norm with { Source = "aym-individual" };
        if (SearchCacheKey.From(norm) == SearchCacheKey.From(norm with { Filters = new(EsasNo: "2025/237") }))
            throw new Exception("AYM norm filters must isolate server pages.");
        var first = await client.Search(norm, () => { }, CancellationToken.None);
        if (first.Documents.Count != 1 || first.Documents[0].EsasNo != "2025/237" ||
            first.Documents[0].Url != CourtPortalSearchClient.AymOrigin +
                "/kbb/pages/search/NormDenetimi?id=a2JiOjIwZmY0M2Q2LTI4MDUtNDA0NC05YmZkLTQwMTJiNTgyM2I0OQ&type=NormDenetimi")
            throw new Exception("AYM norm parsing failed.");
        try
        {
            await client.Search(bb, () => throw new Exception("Host grant was consumed during cooldown."), CancellationToken.None);
            throw new Exception("Same-host AYM rate limit was not applied.");
        }
        catch (ResearchFailure error) when (error.Code == "rate-limited" && handler.Calls == 1) { }

        clock.Now += RequestBudget.MinimumInterval;
        var second = await client.Search(bb, () => { }, CancellationToken.None);
        if (second.Documents.Count != 1 || second.Documents[0].KararNo != "2021/833" ||
            second.Documents[0].Url != CourtPortalSearchClient.AymOrigin +
                "/kbb/pages/search/BireyselBasvuru?id=a2JiOjRjZWMzYmQ3LWNlN2QtNGU3My04MWUzLWRkMjZlMjg2NzQyYw&type=BireyselBasvuru")
            throw new Exception("AYM individual parsing or private record filtering failed.");

        var challenge = new StubHandler(message =>
        {
            if (message.RequestUri?.AbsoluteUri != "https://kyb.uyap.gov.tr/arama")
                throw new Exception("KYB list must not run after a verification challenge.");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"status":"EXCEPTION","detailMessage":"DisplayCaptcha"}""",
                    Encoding.UTF8, "application/json")
            };
        });
        using var kybHttp = new HttpClient(challenge);
        var kyb = new OfficialSearchClient(new OfficialTransport(kybHttp, new RequestBudget(directory, clock), clock), clock);
        var query = new SearchRequest("kyb", "hakaret", 1, new());
        try
        {
            await kyb.Search(query, () => { }, CancellationToken.None);
            throw new Exception("KYB challenge was accepted.");
        }
        catch (ResearchFailure error) when (error.Code == "blocked" && error.RetryAt == clock.Now.AddHours(24)) { }
        try
        {
            await kyb.Search(query, () => throw new Exception("KYB grant was consumed during cooldown."), CancellationToken.None);
            throw new Exception("KYB challenge cooldown was ignored.");
        }
        catch (ResearchFailure error) when (error.Code == "rate-limited" && challenge.Calls == 1) { }

        await CheckDirectDecisions(directory, clock);
        await CheckSayistay(directory, clock);
        Console.WriteLine("Court portals OK · AYM scope · KYB challenge · direct Yargıtay and Danıştay JSON · Sayıştay decision and empty response");
    }

    private static async Task CheckDirectDecisions(string directory, ManualClock clock)
    {
        const string id = "20ff43d6-2805-4044-9bfd-4012b5823b49";
        var handler = new StubHandler(message =>
        {
            var endpoint = message.RequestUri!.GetLeftPart(UriPartial.Path);
            var json = endpoint switch
            {
                CourtDecisionSources.YargitayApi when message.RequestUri.Query.Contains("page=0&size=10", StringComparison.Ordinal) => $$"""
                    {"number":0,"size":10,"totalElements":1,"content":[
                      {"id":"{{id}}","dosyaYil":2025,"dosyaSira":"42","kararYil":2026,"kararSira":7}]}
                    """,
                CourtDecisionSources.YargitayApi => """{"number":0,"size":10,"totalElements":0,"content":[]}""",
                "https://bedesten.adalet.gov.tr/emsal-karar/getEmsalKarar" => """
                    {"metadata":{"FMTY":"SUCCESS"},"data":{"total":2,"emsalKararList":[
                      {"documentId":123,"itemType":{"name":"DANISTAYKARAR"},"esasNo":"2025/42"}]}}
                    """,
                _ => throw new InvalidOperationException("Unexpected direct decision endpoint.")
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        });
        using var http = new HttpClient(handler);
        var client = new OfficialSearchClient(new OfficialTransport(http, new RequestBudget(directory, clock), clock), clock);
        var query = new SearchRequest(CourtDecisionSources.CourtOfCassation, "hakaret", 1, new());
        var yargitay = await client.Search(query, () => { }, CancellationToken.None);
        var decision = yargitay.Documents.Single();
        if (decision.Id != $"{CourtDecisionSources.CourtOfCassation}:{id}" ||
            decision is not { EsasNo: "2025/42", KararNo: "2026/7" })
            throw new InvalidOperationException("Direct Yargıtay response lost the verified decision or citation.");

        clock.Now += RequestBudget.IntervalFor(OfficialBudgetHosts.Yargitay);
        try
        {
            await client.Search(query with { Page = 2 }, () => { }, CancellationToken.None);
            throw new InvalidOperationException("Direct Yargıtay accepted the wrong response page.");
        }
        catch (ResearchFailure error) when (error.Code == "source-changed") { }

        var danistay = await client.Search(query with { Source = CourtDecisionSources.CouncilOfState }, () => { }, CancellationToken.None);
        if (danistay.HasMore != false || danistay.Total != 2 ||
            danistay.Documents.Single() is not { Id: "danistay-portal:123", EsasNo: "2025/42" })
            throw new InvalidOperationException("Danıştay did not preserve its exact decision identity and first-page boundary.");
    }

    private static async Task CheckSayistay(string directory, ManualClock clock)
    {
        var handler = new StubHandler(message =>
        {
            if (message.Method != HttpMethod.Post || message.RequestUri?.AbsoluteUri !=
                SayistaySearchClient.Origin + "/KararlarDaire/DataTablesList")
                throw new InvalidOperationException("Unexpected Sayıştay form endpoint.");
            var form = message.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            var json = form.Contains("KararlarDaireAra.WEBKARARMETNI=ihale", StringComparison.Ordinal)
                ? """
                    {"recordsFiltered":1,"data":[{"Id":"1234","KARARNO":"/77","KARARTRH":"2025-01-07T00:00:00",
                      "YARGILAMADAIRESI":"1. Daire","DOSYANO":"2025/2"}]}
                    """
                : """{"recordsFiltered":0,"data":[]}""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        });
        using var http = new HttpClient(handler);
        var client = new OfficialSearchClient(new OfficialTransport(http, new RequestBudget(directory, clock), clock), clock);
        var input = new SearchRequest("sayistay-daire", "ihale", 1, new());
        var result = await client.Search(input, () => { }, CancellationToken.None);
        if (result.Documents.Single() is not { Id: "sayistay-daire:1234", DecisionDate: "2025-01-07", EsasNo: "2025/2" })
            throw new InvalidOperationException("Unexpected Sayıştay decision identity or date.");
        clock.Now += RequestBudget.MinimumInterval;
        var empty = await client.Search(input with { Query = "yok" }, () => { }, CancellationToken.None);
        if (empty.Total != 0 || empty.Documents.Count != 0)
            throw new InvalidOperationException("An empty Sayıştay response should have no decision cards.");
    }
}
