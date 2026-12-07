using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class EcliItGazetteChecks
{
    private const string Query = "ECLI:IT:COST:2026:13 | 2026-02-04 | T-260013";
    private const string Source = EcliItGazetteSearchClient.Source;
    private const string Pdf = "https://www.gazzettaufficiale.it/eli/gu/2026/02/04/5/s1/pdf";
    private const string Document = """
        <div id="testa_atto">
          <h2 class="consultazione">N. 13 SENTENZA 21 ottobre 2025- 3 febbraio 2026</h2>
          <h3 class="consultazione">Sample subject (T-260013)
            <span class="link_gazzetta"><a href="https://www.gazzettaufficiale.it/eli/gu/2026/02/04/5/s1/pdf">
            (GU 1<sup>a</sup> Serie Speciale - Corte Costituzionale n.5 del 4-2-2026)</a></span>
          </h3>
        </div>
        """;

    internal static void Run()
    {
        using var arguments = JsonDocument.Parse(JsonSerializer.Serialize(new { source = Source, query = Query }));
        var request = SearchRequest.Parse(arguments.RootElement);
        if (request.Source != Source || EcliItGazetteSearchClient.Address(request.Query).AbsoluteUri !=
            "https://www.gazzettaufficiale.it/eli/id/2026/02/04/T-260013/s1")
            throw new InvalidOperationException("Italy official Gazette search route changed.");

        var verified = Read(Document);
        var sameMonth = Read(Document.Replace("21 ottobre 2025- 3 febbraio 2026", "2 - 3 febbraio 2026", StringComparison.Ordinal));
        if (verified.DecisionDate != "2025-10-21" || verified.KararNo != "ECLI:IT:COST:2026:13" ||
            verified.Details?["filedOn"] != "2026-02-03" || verified.Details["gazettePublishedOn"] != "2026-02-04" ||
            verified.Details["gazettePdfUrl"] != Pdf || verified.Details["gazetteIssue"] != "5" ||
            verified.Sha256.Length != 64 || verified.Text.Length != 0 || sameMonth.DecisionDate != "2026-02-02")
            throw new InvalidOperationException("Italy Gazette identity, separate dates or metadata-only output changed.");

        Expect("source-changed", () => Read(Document.Replace("N. 13", "N. 14", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("T-260013", "T-260014", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("gazzettaufficiale.it", "example.com", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("n.5", "n.6", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Document.Replace("4-2-2026", "5-2-2026", StringComparison.Ordinal)));
        Expect("source-changed", () => Read("<html><h2>Security check</h2></html>"));
        Expect("invalid-query", () => EcliItGazetteSearchClient.Address("ECLI:IT:COST:2026:13"));
        Expect("unsupported-filter", () => EcliItGazetteSearchClient.Validate(Source, Query, 2, new()));
        Console.WriteLine("Italy official Gazette OK · exact ECLI tuple and issue PDF link · separate decision, filing and publication dates");
        CheckCourtRdf();
    }

    private static void CheckCourtRdf()
    {
        const string ecli = "ECLI:IT:COST:2024:192";
        const string row = """
            {
              "identifier":{"type":"uri","value":"https://e-justice.europa.eu/ecli/IT001/lang/1509956393435/ECLI:IT:COST:2024:192.html"},
              "number":{"type":"literal","value":"192"},
              "year":{"type":"literal","value":"2024"},
              "kind":{"type":"uri","value":"https://dati.cortecostituzionale.it/ontology/TipoPronuncia/Sentenza"},
              "label":{"type":"literal","value":"Sentenza 192/2024"}
            }
            """;
        const string response = """{"head":{"vars":["identifier","number","year","kind","label"]},"results":{"bindings":[{ROWS}]}}""";
        var identity = ItalianEcliIdentity.Parse(ecli);
        using var arguments = JsonDocument.Parse(JsonSerializer.Serialize(new { source = Source, query = ecli }));
        var valid = ReadRdf(row);
        if (SearchRequest.Parse(arguments.RootElement).Query != ecli || valid is null || valid.KararNo != ecli ||
            valid.Id != $"ecli-it:rdf:{ecli}" ||
            valid.DecisionDate != "" || valid.Text != "" || valid.Sha256.Length != 64 ||
            valid.Details?["proof"] != "official-italy-constitutional-court-rdf" ||
            EcliItCourtRdfSearchClient.Address(identity).Host != OfficialBudgetHosts.ItalianCourtOpenData || ReadRdf("") is not null)
            throw new InvalidOperationException("Italy official RDF identity or metadata scope changed.");

        Expect("source-changed", () => ReadRdf(row.Replace(":2024:192.html", ":2024:193.html", StringComparison.Ordinal)));
        Expect("source-changed", () => ReadRdf(row.Replace("e-justice.europa.eu", "example.com", StringComparison.Ordinal)));
        Expect("source-changed", () => ReadRdf(row + "," + row));
        Console.WriteLine("Italy official court RDF OK · bare ECLI, published identifier and entity fields · no inferred decision date");

        SearchDocument? ReadRdf(string rows) => EcliItCourtRdfSearchClient.Parse(
            Encoding.UTF8.GetBytes(response.Replace("{ROWS}", rows, StringComparison.Ordinal)), identity, default);
    }

    private static SearchDocument Read(string html) => EcliItGazetteSearchClient.Parse(Encoding.UTF8.GetBytes(html), Query, default);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected Italian Gazette failure '{code}'.");
    }
}
