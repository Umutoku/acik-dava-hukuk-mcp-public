using System.Text;
using AcikDava.HukukMcp;

internal static class EcliDeChecks
{
    private const string Identifier = "ECLI:DE:BVerfG:2021:rs20210324.1bvr265618";
    private const string Decision = """
        {"@type":"hydra:Collection","totalItems":1,"member":[{"item":{
        "ecli":"ECLI:DE:BVerfG:2021:rs20210324.1bvr265618","documentNumber":"TEST123",
        "courtName":"BVerfG","decisionDate":"2021-03-24","inLanguage":"de","documentType":"Beschluss",
        "fileNumbers":["1 BvR 2656/18"],"titleLine":"Klimaschutz","@id":"https://example.invalid/"}}]}
        """;

    internal static void Run()
    {
        EcliDeSearchClient.Validate(EcliDeSearchClient.Source, Identifier, 1, new());
        Expect("invalid-query", () => EcliDeSearchClient.Validate(EcliDeSearchClient.Source, "ECLI:NL:HR:2020:1", 1, new()));
        Expect("unsupported-filter", () => EcliDeSearchClient.Validate(EcliDeSearchClient.Source, Identifier, 2, new()));
        var row = Parse(Decision).Documents.Single();
        if (row.KararNo != Identifier || row.DecisionDate != "2021-03-24" || row.EsasNo != "1 BvR 2656/18" ||
            !row.Url.EndsWith("/v1/rechtsprechung/TEST123.html", StringComparison.Ordinal) || row.Sha256.Length != 0 ||
            row.Details?["publicationStatus"] != "metadata-only")
            throw new InvalidOperationException("German federal ECLI must return the exact case and an official fixed-host link.");
        if (Parse("""{"@type":"hydra:Collection","totalItems":0,"member":[]}""") is not { Total: 0, HasMore: false, Documents.Count: 0 })
            throw new InvalidOperationException("An empty federal ECLI collection must remain empty.");
        Expect("source-changed", () => Parse(Decision.Replace("2021-03-24", "2020-03-24", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse(Decision.Replace("TEST123", "../external", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse(Decision.Replace("265618", "265619", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse(Decision.Replace("totalItems\":1", "totalItems\":2", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse("{broken"));
        Console.WriteLine("German federal ECLI OK · exact identifier and decision date · fixed official link · empty and conflicting responses");
    }

    private static SearchPage Parse(string input) =>
        EcliDeSearchClient.Parse(Encoding.UTF8.GetBytes(input), Identifier, DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected German ECLI failure {code}.");
    }
}
