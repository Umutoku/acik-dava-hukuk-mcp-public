using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AcikDava.HukukMcp;

internal static class CompetitionOpenDatasetChecks
{
    private const string Valid = """
        {"AT.40099":{"metadata":{"caseNumber":["AT.40099"],"caseInstrument":["Antitrust & Cartels"],
            "caseTitle":["Example software platform"],"caseCartel":["Antitrust"]},
            "decisions":[{"metadata":{"decisionNumber":["{A5F2EAF8-45F0-4C85-A110-14CEACB5059F}"],
              "decisionAdoptionDate":["2018-07-18"],"decisionTypes":["{\"code\":\"type\",\"label\":\"Infringement\"}"]},
              "decisionAttachments":[
                  {"metadata":{"attachmentLink":["https://example.invalid/competition/antitrust/cases/dec_docs/40099/40099_1_1.pdf"],
                      "attachmentLanguage":["EN"]}},
                  {"metadata":{"attachmentLink":["https://ec.europa.eu/competition/antitrust/cases/dec_docs/40099/40547_1_1.pdf"],
                      "attachmentLanguage":["EN"]}},
                  {"metadata":{"attachmentLink":["https://ec.europa.eu/competition/antitrust/cases/dec_docs/40099/40099_1_1.pdf"],
                      "attachmentLanguage":["EN"]}}]}]}}
        """;

    internal static async Task Run()
    {
        var directory = Path.Combine(Path.GetTempPath(), "hukuk-comp-" + Guid.NewGuid().ToString("N"));
        var clock = TimeProvider.System;
        var dataset = new CompetitionOpenDataset(directory, clock);
        var request = new SearchRequest(CompetitionOpenDataset.Source, "AT.40099", 1, new SearchFilters());
        try
        {
            await Expect("local-data-missing", () => Task.FromResult(dataset.Search(request, Noop, CancellationToken.None)));
            using var success = new HttpClient(new Distribution(Valid));
            var refreshed = await dataset.Refresh(new OfficialTransport(success, new RequestBudget(directory, clock), clock), CancellationToken.None);
            if (refreshed != 1) throw new InvalidOperationException("Expected one Commission case");

            using var malformed = new HttpClient(new Distribution("""{"AT.40099":"invalid"}"""));
            var isolatedBudget = new RequestBudget(Path.Combine(directory, "fixture-second-request"), clock);
            await Expect("source-changed", () =>
                dataset.Refresh(new OfficialTransport(malformed, isolatedBudget, clock), CancellationToken.None));

            var reopened = new CompetitionOpenDataset(directory, clock);
            var approved = false;
            var decision = reopened.Search(request, () => approved = true, CancellationToken.None).Documents.Single();
            if (!approved || decision.EsasNo != "AT.40099" || decision.DecisionDate != "2018-07-18" ||
                decision.Url != "https://ec.europa.eu/competition/antitrust/cases/dec_docs/40099/40099_1_1.pdf" ||
                decision.Details?.GetValueOrDefault("decisionType") != "Infringement" ||
                decision.Details?.GetValueOrDefault("caseCategory") != "Antitrust")
                throw new InvalidOperationException("Expected saved Commission public decision");
            var filtered = reopened.Search(request with { Filters = new SearchFilters(From: "2019-01-01") },
                Noop, CancellationToken.None);
            if (filtered.Documents.Count != 0) throw new InvalidOperationException("Expected adoption-date filter");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private static void Noop() { }

    private static async Task Expect<T>(string code, Func<Task<T>> work)
    {
        try { await work(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }

    private sealed class Distribution(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method != HttpMethod.Get || request.RequestUri?.IdnHost != OfficialBudgetHosts.EuCompetitionOpenData ||
                request.RequestUri.AbsolutePath != "/case-data-AT.json")
                throw new InvalidOperationException("Unexpected Commission data route");
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(json));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
