using System.IO.Compression;
using System.Text;
using System.Text.Json;

using AcikDava.HukukMcp;

internal static class FinlexPrivacyDecisionChecks
{
    private const string Source = FinlexPrivacyDecisionSearchClient.Source;
    private const string Id = "2025/2443";
    private const string Work = "/akn/fi/judgment/data-protection-ombudsman-decision/" + Id;
    private const string Response = $"""
        <akomaNtoso xmlns="http://docs.oasis-open.org/legaldocml/ns/akn/3.0">
          <judgment name="main"><meta><identification>
            <FRBRWork>
              <FRBRuri value="{Work}"/>
              <FRBRalias name="diaryNumber" value="TSV/61/2021"/>
              <FRBRdate name="dateIssued" date="2025-01-15"/>
              <FRBRcountry value="fi"/>
              <FRBRsubtype value="data-protection-ombudsman-decision"/>
              <FRBRnumber value="2443"/>
            </FRBRWork>
            <FRBRExpression>
              <FRBRuri value="{Work}/fin@"/>
              <FRBRdate name="dateIssued" date="2025-01-15"/>
              <FRBRlanguage language="fin"/>
            </FRBRExpression>
          </identification></meta><judgmentBody><p>excluded content</p></judgmentBody></judgment>
        </akomaNtoso>
        """;

    internal static void Run()
    {
        using var requestJson = JsonDocument.Parse($$"""{"source":"{{Source}}","query":"{{Id}}"}""");
        var request = SearchRequest.Parse(requestJson.RootElement);
        if (request.Query != Id || FinlexPrivacyDecisionSearchClient.Address(Id).AbsoluteUri !=
            "https://opendata.finlex.fi/finlex/avoindata/v1" + Work + "/fin%40")
            throw new InvalidOperationException("Finlex request changed its exact identity or route.");
        Expect("invalid-query", () => FinlexPrivacyDecisionSearchClient.Validate(Source, "2025/2443/fin@", 1, new()));
        Expect("unsupported-filter", () => FinlexPrivacyDecisionSearchClient.Validate(Source, Id, 2, new()));

        var result = Parse(Response);
        if (result is not { EsasNo: "TSV/61/2021", KararNo: Id, DecisionDate: "2025-01-15", Text: "", Sha256.Length: 64 } ||
            result.Details?["license"] != "CC BY 4.0")
            throw new InvalidOperationException("The valid Finlex XML lost record evidence or exposed its body.");
        var compressed = FinlexPrivacyDecisionSearchClient.Parse(Gzip(Response), Id, DateTimeOffset.UnixEpoch);
        if (compressed.Sha256 != result.Sha256 || compressed.KararNo != result.KararNo)
            throw new InvalidOperationException("Finlex compression changed the verified XML digest.");

        Expect("source-changed", () => Parse(Response.Replace("value=\"2443\"", "value=\"2444\"", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse(Response.Replace("language=\"fin\"", "language=\"swe\"", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse(Response.Replace("<FRBRcountry", "<FRBRdate name=\"dateIssued\" date=\"2025-02-15\"/><FRBRcountry", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse("<!DOCTYPE akomaNtoso [<!ENTITY x 'blocked'>]>" + Response));
        Expect("too-large", () => FinlexPrivacyDecisionSearchClient.Parse(
            Gzip(Response + new string(' ', 1024 * 1024)), Id, DateTimeOffset.UnixEpoch));
        Console.WriteLine("Finlex privacy decision OK · exact AKN work, expression, date and fingerprint · no decision body");
    }

    private static SearchDocument Parse(string xml) =>
        FinlexPrivacyDecisionSearchClient.Parse(Encoding.UTF8.GetBytes(xml), Id, DateTimeOffset.UnixEpoch);

    private static byte[] Gzip(string xml)
    {
        using var result = new MemoryStream();
        using (var gzip = new GZipStream(result, CompressionMode.Compress, leaveOpen: true))
            gzip.Write(Encoding.UTF8.GetBytes(xml));
        return result.ToArray();
    }

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Finlex expected {code}.");
    }
}
