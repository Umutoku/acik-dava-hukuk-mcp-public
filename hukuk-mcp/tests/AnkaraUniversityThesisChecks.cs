using AcikDava.HukukMcp;
using System.Text;

internal static class AnkaraUniversityThesisChecks
{
    private const string Source = "ankara-university-thesis";
    private const string Handle = "20.500.12575/72813";
    private const string RecordId = "oai:dspace.ankara.edu.tr:" + Handle;
    private const string Endpoint = "https://dspace.ankara.edu.tr/server/oai/request";

    internal static void Run()
    {
        UniversityThesisSearchClient.Validate(Source, Handle, 1, new());
        Expect("invalid-query", () => UniversityThesisSearchClient.Validate(Source, "https://hdl.handle.net/" + Handle, 1, new()));
        Expect("invalid-query", () => UniversityThesisSearchClient.Validate(Source, "20.500.98765/72813", 1, new()));
        Expect("unsupported-filter", () => UniversityThesisSearchClient.Validate(Source, Handle, 2, new()));
        var address = UniversityThesisSearchClient.Address(Source, Handle);
        if (address.AbsoluteUri != Endpoint + "?verb=GetRecord&metadataPrefix=oai_dc&identifier=oai%3Adspace.ankara.edu.tr%3A20.500.12575%2F72813")
            throw new InvalidOperationException("The Handle did not resolve to the exact official OAI endpoint.");

        var recordXml = Envelope(Record());
        var result = Parse(recordXml);
        if (result is not { KararNo: Handle, Title: "Sentetik tez başlığı", DecisionDate.Length: 0, Text.Length: 0, Sha256.Length: 64 } ||
            result.Url != "https://hdl.handle.net/" + Handle || result.Details?["publicationYear"] != "2020" ||
            result.Details["documentType"] != "masterThesis" || result.Details["rights"] != "openAccess" ||
            result.Details.Values.Any(value => value.Contains("SYNTHETIC PRIVATE", StringComparison.Ordinal)))
            throw new InvalidOperationException("The OAI response did not preserve public bibliographic metadata without exposing the author or abstract.");

        if (Parse(recordXml.Replace("2026-11-30T09:46:30Z", "2026-11-30T09:47:30Z"))?.Sha256 != result.Sha256)
            throw new InvalidOperationException("The response timestamp changed the thesis record fingerprint.");
        if (Parse(Envelope("""<error code="idDoesNotExist">Missing record</error>""")) is not null ||
            Parse(Envelope($"""<GetRecord><record><header status="deleted"><identifier>{RecordId}</identifier></header></record></GetRecord>""")) is not null ||
            Parse(Envelope(Record(rights: "restrictedAccess"))) is not null || Parse(Envelope(Record(type: "article"))) is not null)
            throw new InvalidOperationException("Unavailable, restricted and out-of-scope records must return empty results.");

        Expect("source-changed", () => Parse(Envelope(Record(identifier: RecordId + "1"))));
        Expect("source-changed", () => Parse(recordXml.Replace("https://dspace.ankara.edu.tr/", "https://example.org/")));
        Expect("source-changed", () => Parse(recordXml.Replace("http://hdl.handle.net/", "http://example.org/")));
        Expect("source-changed", () => Parse(recordXml.Replace("<dc:date>2020</dc:date>", "<dc:date>2020</dc:date><dc:date>2019</dc:date>")));
        Expect("source-changed", () => Parse(recordXml.Replace("xmlns:dc=", "xmlns:other=")));
        Expect("source-changed", () => Parse("<!DOCTYPE OAI-PMH [<!ENTITY unsafe SYSTEM 'https://example.org/'>]>" + recordXml));
        Console.WriteLine("Ankara University thesis OAI OK · exact identity, open metadata, privacy and fail-closed parsing");
    }

    private static SearchDocument? Parse(string xml) =>
        UniversityThesisSearchClient.Parse(Encoding.UTF8.GetBytes(xml), Source, Handle, DateTimeOffset.UnixEpoch);

    private static string Envelope(string body) => $$"""
        <OAI-PMH xmlns="http://www.openarchives.org/OAI/2.0/">
          <responseDate>2026-11-30T09:46:30Z</responseDate>
          <request verb="GetRecord" identifier="{{RecordId}}" metadataPrefix="oai_dc">{{Endpoint}}</request>
          {{body}}
        </OAI-PMH>
        """;

    private static string Record(string type = "masterThesis", string rights = "openAccess", string identifier = RecordId) => $$"""
        <GetRecord><record><header><identifier>{{identifier}}</identifier></header><metadata>
          <oai_dc:dc xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:oai_dc="http://www.openarchives.org/OAI/2.0/oai_dc/">
            <dc:title>Sentetik tez başlığı</dc:title><dc:title>Synthetic thesis title</dc:title>
            <dc:creator>SYNTHETIC PRIVATE author</dc:creator><dc:description>SYNTHETIC PRIVATE body</dc:description>
            <dc:publisher>Ankara : Ankara Üniversitesi</dc:publisher><dc:date>2021-03-18T19:58:25Z</dc:date><dc:date>2020</dc:date>
            <dc:type>{{type}}</dc:type><dc:identifier>http://hdl.handle.net/{{Handle}}</dc:identifier>
            <dc:language>tr</dc:language><dc:rights>{{rights}}</dc:rights>
          </oai_dc:dc>
        </metadata></record></GetRecord>
        """;

    private static void Expect(string code, Action operation)
    {
        try { operation(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected Ankara University thesis failure {code}.");
    }
}
