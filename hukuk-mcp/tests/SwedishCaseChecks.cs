using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class SwedishCaseChecks
{
    private const string Publication = "55d7d92c-32df-4968-9df3-a346afe239e5";
    private const string Document = """
        {
            "id":"55d7d92c-32df-4968-9df3-a346afe239e5",
            "gruppKorrelationsnummer":"a36ef543-9e16-442f-970d-1d473d405a27",
            "domstol":{"domstolKod":"HDO","domstolNamn":"Högsta domstolen"},
            "avgorandedatum":"2026-11-19",
            "malNummerLista":["B 9212-26"],
            "benamning":"Synthetic title with private data",
            "innehall":"Synthetic person and judgment body",
            "bilagaLista":[{"url":"https://external.invalid/private"}]
        }
        """;

    internal static void Run()
    {
        var id = Guid.Parse(Publication);
        var result = Read(Document);
        if (result.KararNo != Publication || result.EsasNo != "B 9212-26" || result.DecisionDate != "2026-11-19" ||
            result.Court != "Högsta domstolen" || result.Title != "Högsta domstolen · B 9212-26" || result.Text.Length != 0 ||
            result.Details is null || result.Details.ContainsKey("ecli") || result.Details.Count != 6 ||
            result.Url != "https://rattspraxis.etjanst.domstol.se/sok/publicering/a36ef543-9e16-442f-970d-1d473d405a27?domstolskod=HDO")
            throw new InvalidOperationException("Swedish publication must return verified registry metadata only.");

        var officialEcli = Read(Document.Replace("\"innehall\":", "\"ecliNummer\":\"ECLI:SE:HDO:2026:9212.26\",\"innehall\":", StringComparison.Ordinal));
        if (officialEcli.Details?.GetValueOrDefault("ecli") != "ECLI:SE:HDO:2026:9212.26")
            throw new InvalidOperationException("An explicitly published Swedish ECLI must survive metadata selection.");
        Expect("source-changed", () => Read(Document.Replace(Publication, Guid.Empty.ToString(), StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("a36ef543-9e16-442f-970d-1d473d405a27", "not-a-group", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("2026-11-19", "19.11.2026", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("B 9212-26", "not-a-docket", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("\"innehall\":", "\"ecliNummer\":\"ECLI:SE:HDO:2025:9212.26\",\"innehall\":", StringComparison.Ordinal)));
        var numberLikeUuid = "55d7d92c-32df-4968-9df3-a5321234567b";
        if (Request(SwedishCaseSearchClient.Source, numberLikeUuid).Query != numberLikeUuid)
            throw new InvalidOperationException("A typed public UUID must pass the strictly scoped public query validation.");
        Expect("invalid-query", () => Request(SwedishCaseSearchClient.Source, numberLikeUuid + " example@example.invalid"));
        Expect("invalid-query", () => Request(SwedishCaseSearchClient.Source, " " + numberLikeUuid));
        Expect("invalid-query", () => Request("bedesten", numberLikeUuid));
        Expect("unsupported-filter", () => SwedishCaseSearchClient.Validate(SwedishCaseSearchClient.Source, Publication, 2, new()));
        Console.WriteLine("Swedish publication UUID OK · public metadata only · exact identity and date · optional issuer ECLI");

        SearchDocument Read(string json) => SwedishCaseSearchClient.Parse(Encoding.UTF8.GetBytes(json), id, DateTimeOffset.UnixEpoch);
    }

    private static SearchRequest Request(string source, string query) =>
        SearchRequest.Parse(JsonSerializer.SerializeToElement(new { source, query }));

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected Swedish publication failure {code}.");
    }
}
