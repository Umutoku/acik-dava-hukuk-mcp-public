using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class FinlexTreatyChecks
{
    private const string Source = FinlexTreatySearchClient.Source;
    private const string Id = "2024/68";
    private const string Work = "/akn/fi/doc/treaty/" + Id;
    private const string Response = $"""
        <akomaNtoso xmlns="http://docs.oasis-open.org/legaldocml/ns/akn/3.0">
          <doc name="main"><meta><identification>
            <FRBRWork>
              <FRBRuri value="{Work}"/><FRBRcountry value="fi"/>
              <FRBRsubtype value="treaty"/><FRBRnumber value="68"/>
              <FRBRdate name="dateSigned" date="2024-07-04"/>
              <FRBRdate name="datePublished" date="2024-07-08"/>
            </FRBRWork>
            <FRBRExpression>
              <FRBRuri value="{Work}/fin@"/><FRBRlanguage language="fin"/>
              <FRBRdate name="dateSigned" date="2024-07-04"/>
              <FRBRdate name="datePublished" date="2024-07-08"/>
            </FRBRExpression>
          </identification></meta><preface><p><docNumber>68/2024</docNumber>
            <docTitle>Valtioneuvoston asetus</docTitle></p></preface>
          <mainBody><p>Excluded record body</p></mainBody></doc>
        </akomaNtoso>
        """;

    internal static void Run()
    {
        using var input = JsonDocument.Parse($$"""{"source":"{{Source}}","query":"{{Id}}"}""");
        if (SearchRequest.Parse(input.RootElement).Query != Id)
            throw new InvalidOperationException("Finlex treaty is detached from public search.");
        Expect("invalid-query", () => FinlexTreatySearchClient.Validate(Source, "1985/68", 1, new()));
        Expect("unsupported-filter", () => FinlexTreatySearchClient.Validate(Source, Id, 2, new()));
        var row = Read(Response);
        if (row is not { KararNo: Id, DecisionDate: "", Text: "", Sha256.Length: 64 } ||
            row.Details?["documentSignedOn"] != "2024-07-04" || row.Details?["publicationDate"] != "2024-07-08" ||
            row.Details.ContainsKey("entryIntoForce"))
            throw new InvalidOperationException("Finlex treaty dates or evidence scope changed.");
        Expect("source-changed", () => Read(Response.Replace("68/2024", "69/2024", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Response.Replace("2024-07-08", "2025-07-08", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Response.Replace("<docTitle>", "<docTitle>Duplicate</docTitle><docTitle>", StringComparison.Ordinal)));
        Console.WriteLine("Finlex Treaty Series OK · own publication/date identity · signing distinct · metadata only");
    }

    private static SearchDocument Read(string xml) => FinlexTreatySearchClient.Parse(Encoding.UTF8.GetBytes(xml), Id, DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Finlex treaty expected {code}.");
    }
}
