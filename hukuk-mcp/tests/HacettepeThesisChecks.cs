using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class HacettepeThesisChecks
{
    private const string Source = UniversityThesisSearchClient.Hacettepe;
    private const string Handle = "11655/24961";
    private const string RecordId = "oai:openaccess.hacettepe.edu.tr:" + Handle;
    private const string Endpoint = "https://openaccess.hacettepe.edu.tr/server/oai/request";
    private const string Namespace = "info:eu-repo/semantics/";
    private const string Synthetic = $$"""
        <OAI-PMH xmlns="http://www.openarchives.org/OAI/2.0/">
          <request verb="GetRecord" metadataPrefix="oai_dc" identifier="{{RecordId}}">{{Endpoint}}</request>
          <GetRecord>
            <record>
              <header><identifier>{{RecordId}}</identifier></header>
              <metadata>
                <oai_dc:dc xmlns:oai_dc="http://www.openarchives.org/OAI/2.0/oai_dc/" xmlns:dc="http://purl.org/dc/elements/1.1/">
                  <dc:title>Sentetik Tez Künyesi</dc:title>
                  <dc:type>{{Namespace}}masterThesis</dc:type>
                  <dc:rights>{{Namespace}}openAccess</dc:rights>
                  <dc:publisher>Sosyal Bilimler Enstitüsü</dc:publisher>
                  <dc:identifier>http://hdl.handle.net/{{Handle}}</dc:identifier>
                  <dc:date>2021-05-31</dc:date><dc:date>2021</dc:date>
                  <dc:language>tur</dc:language>
                  <dc:creator>sentetik-yazar</dc:creator><dc:description>sentetik-tam-metin</dc:description>
                </oai_dc:dc>
              </metadata>
            </record>
          </GetRecord>
        </OAI-PMH>
        """;

    internal static void Run()
    {
        using var request = JsonDocument.Parse("""{"source":"hacettepe-thesis","query":"11655/24961"}""");
        if (SearchRequest.Parse(request.RootElement).Query != Handle ||
            UniversityThesisSearchClient.Address(Source, Handle).AbsoluteUri !=
                Endpoint + "?verb=GetRecord&metadataPrefix=oai_dc&identifier=oai%3Aopenaccess.hacettepe.edu.tr%3A11655%2F24961")
            throw new InvalidOperationException("Hacettepe request did not retain the exact official Handle.");

        var result = Parse(Synthetic);
        if (result is not { Source: Source, KararNo: Handle, Text: "", Sha256.Length: 64 } ||
            result.Details is not { } details || details["proof"] != "official-hacettepe-oai-dc" ||
            details["publisher"] != "Sosyal Bilimler Enstitüsü" || details["publicationYear"] != "2021" ||
            details["documentType"] != "masterThesis" || details["rights"] != Namespace + "openAccess" ||
            JsonSerializer.Serialize(result).Contains("sentetik-", StringComparison.Ordinal))
            throw new InvalidOperationException("Hacettepe parser lost evidence or returned fields outside the bibliographic scope.");

        if (Parse(Synthetic.Replace(Namespace + "openAccess", Namespace + "restrictedAccess", StringComparison.Ordinal)) is not null ||
            Parse(Synthetic.Replace(Namespace + "openAccess", "openAccess", StringComparison.Ordinal)) is not null ||
            Parse(Synthetic.Replace(Namespace + "masterThesis", Namespace + "article", StringComparison.Ordinal)) is not null)
            throw new InvalidOperationException("Hacettepe parser accepted unverified access or document types.");

        Expect("source-changed", () => Parse(Synthetic.Replace(Endpoint, "https://example.invalid/oai", StringComparison.Ordinal)));
        Expect("source-changed", () => Parse(Synthetic.Replace("http://hdl.handle.net/11655/24961", "http://hdl.handle.net/11655/24962", StringComparison.Ordinal)));
        Expect("invalid-query", () => UniversityThesisSearchClient.Validate(Source, "20.500.12575/72813", 1, new()));
        Console.WriteLine("Hacettepe open thesis OK · exact repository Handle and declared open access · metadata only");
    }

    private static SearchDocument? Parse(string xml) =>
        UniversityThesisSearchClient.Parse(Encoding.UTF8.GetBytes(xml), Source, Handle, DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Hacettepe expected {code}.");
    }
}
