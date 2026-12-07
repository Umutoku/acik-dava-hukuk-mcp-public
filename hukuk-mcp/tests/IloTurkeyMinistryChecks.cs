using System.Text;
using AcikDava.HukukMcp;

internal static class IloTurkeyMinistryChecks
{
    private const string Source = TreatyStatusSearchClient.IloTurkeyMinistrySource;
    private const string Query = "C087";
    private const string SelectedPdf = "/medias/7814/c87_published.pdf";
    private const string Html = """
        <h5 class="accordion-title">Other page content</h5>
        <div data-accordion>
          <div data-control><h5 class="accordion-title">ILO Conventions Ratified by T&#252;rkiye</h5></div>
          <div data-content>
            <p>Türkiye has ratified and transposed 3 Conventions, 1 of which is on fundamental rights at work, into Turkish Law. Listed hereinbelow, 2 of these conventions are currently in place.</p>
            <table>
              <tr><td>Convention No</td><td>Title of the Convention&nbsp;</td></tr>
              <tr><td>C 87</td><td><a href="/medias/7814/c87_published.pdf">Convention C087</a></td></tr>
              <tr><td>C 182</td><td><a href="https://elsewhere.invalid/medias/7850/c182_other.pdf">Convention C182</a></td></tr>
              <tr><td>&nbsp;</td><td>&nbsp;</td></tr>
            </table>
            <p>BODY SENTINEL</p>
          </div>
        </div>
        """;

    internal static void Run()
    {
        TreatyStatusSearchClient.Validate(Source, Query, 1, new());
        var row = Read(Html, Query) ?? throw new InvalidOperationException("Missing official selected row.");
        if (row.Source != Source || row.EsasNo != Query || row.Title != "Convention C087" || row.Text.Length != 0 ||
            row.DecisionDate.Length != 0 || row.Details?.GetValueOrDefault("publishedStatus") != "in-force-as-listed-by-ministry" ||
            row.Details.GetValueOrDefault("publishedRatifiedCount") != "3" ||
            row.Details.GetValueOrDefault("publishedInForceCount") != "2" ||
            row.Details.GetValueOrDefault("publisherDocumentUrl") != "https://www.csgb.gov.tr" + SelectedPdf)
            throw new InvalidOperationException("The selected ILO convention must reflect only the official list evidence.");

        if (Read(Html, "C088") is not null ||
            Read(Html, "C182")?.Details?.ContainsKey("publisherDocumentUrl") == true ||
            Read(Html.Replace("c87_published", "c88_published", StringComparison.Ordinal), Query)
                ?.Details?.ContainsKey("publisherDocumentUrl") == true)
            throw new InvalidOperationException("A missing row, external or mismatched attachment escaped the source constraints.");

        Expect("source-changed", () => Read(Html.Replace("Listed hereinbelow, 2", "Listed hereinbelow, 3", StringComparison.Ordinal), Query));
        Expect("source-changed", () => Read(Html.Replace("C 182</td>", "C 87</td>", StringComparison.Ordinal), Query));
        Expect("source-changed", () => Read(Html.Replace("Conventions Ratified", "Conventions Denounced", StringComparison.Ordinal), Query));
        Expect("invalid-query", () => TreatyStatusSearchClient.Validate(Source, "C87", 1, new()));
        Expect("invalid-query", () => TreatyStatusSearchClient.Validate(Source, "C087 | TUR", 1, new()));
        Expect("unsupported-filter", () => TreatyStatusSearchClient.Validate(Source, Query, 2, new()));
        Console.WriteLine("ILO Ministry list OK · exact code and country, published counts and list membership, no inferred dates or absence");
    }

    private static SearchDocument? Read(string html, string query) =>
        IloTurkeyMinistryRecords.Read(Encoding.UTF8.GetBytes(html), IloTurkeyMinistryRecords.Locate(Source, query), DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected ILO Ministry list error {code}.");
    }
}
