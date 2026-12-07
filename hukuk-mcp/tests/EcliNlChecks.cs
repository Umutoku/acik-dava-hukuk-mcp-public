using System.Text;
using AcikDava.HukukMcp;

internal static class EcliNlChecks
{
    private const string Identifier = "ECLI:NL:HR:2016:764";
    private const string Legacy = "http://deeplink.rechtspraak.nl/uitspraak?id=" + Identifier;
    private const string Metadata = """
        <dcterms:identifier>ECLI:NL:HR:2016:764</dcterms:identifier>
        <dcterms:accessRights>public</dcterms:accessRights>
        <dcterms:creator>Hoge Raad</dcterms:creator>
        <dcterms:date>2016-04-29</dcterms:date>
        <dcterms:issued>2016-04-28</dcterms:issued>
        <dcterms:publisher>Raad voor de Rechtspraak</dcterms:publisher>
        <dcterms:language>nl</dcterms:language>
        <dcterms:coverage>NL</dcterms:coverage>
        <dcterms:type>Uitspraak</dcterms:type>
        <psi:zaaknummer>15/05941</psi:zaaknummer>
        """;

    internal static void Run()
    {
        EcliNlSearchClient.Validate(EcliNlSearchClient.Source, Identifier.ToLowerInvariant(), 1, new());
        Expect("invalid-query", () => EcliNlSearchClient.Validate(EcliNlSearchClient.Source, "ECLI:EU:C:2019:6", 1, new()));
        Expect("invalid-query", () => EcliNlSearchClient.Validate(EcliNlSearchClient.Source, "ECLI:NL:HR:2016:７６４", 1, new()));
        Expect("invalid-query", () => EcliNlSearchClient.Validate(EcliNlSearchClient.Source, Identifier + "&return=DOC", 1, new()));
        Expect("unsupported-filter", () => EcliNlSearchClient.Validate(EcliNlSearchClient.Source, Identifier, 2, new()));
        Expect("unsupported-filter", () => EcliNlSearchClient.Validate(EcliNlSearchClient.Source, Identifier, 1, new(From: "2016-04-29")));
        var address = EcliNlSearchClient.MetadataAddress(Identifier);
        Assert(address.Host == OfficialBudgetHosts.RechtspraakData && address.AbsolutePath == "/uitspraken/content" &&
            address.Query == "?id=ECLI%3ANL%3AHR%3A2016%3A764&return=META", "Fixed metadata URL");

        var publication = Parse(Fixture());
        Assert(publication.KararNo == Identifier && publication.Court == "Hoge Raad" && publication.EsasNo == "15/05941" &&
            publication.DecisionDate == "2016-04-29" && publication.Details?["publicationDate"] == "2016-04-30" &&
            publication.Details["publicationStatus"] == "official-publication-linked" &&
            publication.Url == "https://uitspraken.rechtspraak.nl/details?id=ECLI%3ANL%3AHR%3A2016%3A764" &&
            publication.Text.Length == 0, "Exact identity, separate dates, national publication, metadata only");

        var indexOnly = Parse(Fixture(includePublication: false));
        var external = Parse(Fixture(link: "https://external.invalid/uitspraak?id=" + Identifier));
        var crossLinked = Parse(Fixture(link: Legacy + "0"));
        foreach (var document in new[] { indexOnly, external, crossLinked })
            Assert(document.Url == address.AbsoluteUri && document.Details?["publicationStatus"] == "metadata-only" &&
                !document.Details.ContainsKey("publicationDate"), "Unpublished, external, and mismatched links stay metadata-only");

        Expect("source-changed", () => Parse(Fixture().Replace("2016-04-29", "2015-04-29")));
        Expect("source-changed", () => Parse(Fixture().Replace("<dcterms:accessRights>public</dcterms:accessRights>",
            "<dcterms:accessRights>private</dcterms:accessRights>")));
        Expect("source-changed", () => Parse(Fixture().Replace(Identifier, "ECLI:NL:HR:2016:765")));
        Expect("source-changed", () => Parse("<!DOCTYPE open-rechtspraak [<!ENTITY marker 'fake'>]>" + Fixture()));
        Console.WriteLine("Dutch ECLI OK · exact ECLI identity · RDF metadata and dates · verified national link · external and malformed data isolated");
    }

    private static string Fixture(string link = Legacy, bool includePublication = true)
    {
        var publication = includePublication ? $"""
            <rdf:Description rdf:about="{link}">
              <dcterms:identifier>{link}</dcterms:identifier>
              <dcterms:format>text/html</dcterms:format>
              <dcterms:accessRights>public</dcterms:accessRights>
              <dcterms:title>Published national decision</dcterms:title>
              <dcterms:issued>2016-04-30</dcterms:issued>
            </rdf:Description>
            """ : "";
        return $"""
            <open-rechtspraak>
              <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                   xmlns:dcterms="http://purl.org/dc/terms/" xmlns:psi="http://psi.rechtspraak.nl/">
                <rdf:Description>{Metadata}</rdf:Description>
                {publication}
              </rdf:RDF>
            </open-rechtspraak>
            """;
    }

    private static SearchDocument Parse(string xml) =>
        EcliNlSearchClient.Parse(Encoding.UTF8.GetBytes(xml), Identifier, DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action act)
    {
        try
        {
            act();
        }
        catch (ResearchFailure error) when (error.Code == code)
        {
            return;
        }
        throw new InvalidOperationException("Expected Dutch ECLI failure " + code);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
