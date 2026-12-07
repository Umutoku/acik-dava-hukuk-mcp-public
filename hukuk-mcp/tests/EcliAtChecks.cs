using System.Text;
using AcikDava.HukukMcp;

internal static class EcliAtChecks
{
    private const string Ecli = "ECLI:AT:VWGH:2025:RA2025200093.L00";
    private const string Sibling = "ECLI:AT:VWGH:2025:RA2025200093.L01";
    private const string Id = "JWT_2025200093_20250630L00";
    private const string Document = """
        {"Data":{"Metadaten":{
          "Technisch":{"ID":"JWT_2025200093_20250630L00","Applikation":"Vwgh","Organ":"Verwaltungsgerichtshof (VwGH)"},
          "Allgemein":{"Veroeffentlicht":"2025-07-31","DokumentUrl":"https://ogd.ris.bka.gv.at/Dokument.wxe?Abfrage=Vwgh&Dokumentnummer=JWT_2025200093_20250630L00"},
          "Judikatur":{"Dokumenttyp":"Text","Geschaeftszahl":{"item":"Ra 2025/20/0093"},"Entscheidungsdatum":"2025-06-30",
            "EuropeanCaseLawIdentifier":"ECLI:AT:VWGH:2025:RA2025200093.L00","Vwgh":{"Gericht":"Verwaltungsgerichtshof (VwGH)","Entscheidungsart":"Erkenntnis"}}}}}
        """;

    internal static void Run()
    {
        EcliAtSearchClient.Validate(EcliAtSearchClient.Source, Ecli, 1, new());
        Expect("invalid-query", () => EcliAtSearchClient.Validate(EcliAtSearchClient.Source, Ecli[..^4], 1, new()));
        Expect("unsupported-filter", () => EcliAtSearchClient.Validate(EcliAtSearchClient.Source, Ecli, 2, new()));
        var address = EcliAtSearchClient.SearchAddress("ECLI:AT:VWGH:2026:RA2024150079.L00");
        if (address.Host != OfficialBudgetHosts.AustrianRisData ||
            !Uri.UnescapeDataString(address.Query).Contains("Geschaeftszahl=Ra 2024/15/0079&EntscheidungsdatumVon=2026-01-01", StringComparison.Ordinal) ||
            !address.Query.Contains("DokumenttypSucheInEntscheidungstexten=true", StringComparison.Ordinal) ||
            !EcliAtSearchClient.SearchAddress(Sibling).Query.Contains("DokumenttypSucheInRechtssaetzen=true", StringComparison.Ordinal))
            throw new InvalidOperationException("Austrian ECLI must use the official bounded docket and decision year query.");

        var page = Parse(Envelope(Document, 1), Ecli.ToLowerInvariant());
        if (page.Documents.Single() is not { KararNo: Ecli, EsasNo: "Ra 2025/20/0093", DecisionDate: "2025-06-30", Sha256: "" } decision ||
            decision.Details?["sourceLicense"] != "https://creativecommons.org/licenses/by/4.0/" ||
            decision.Details["publishedOn"] != "2025-07-31" || !decision.Url.EndsWith(Id, StringComparison.Ordinal))
            throw new InvalidOperationException("The exact RIS identity, publication date, attribution or official URL was lost.");

        var legalPrinciple = Document.Replace(Ecli, Sibling, StringComparison.Ordinal)
            .Replace(Id, "JWR_2025200093_20250630L01", StringComparison.Ordinal)
            .Replace("\"Text\"", "\"Rechtssatz\"", StringComparison.Ordinal);
        if (Parse(Envelope(legalPrinciple, 1), Sibling).Documents.Single().Details?["documentKind"] != "Rechtssatz" ||
            Parse(Envelope("[" + Document + "," + legalPrinciple + "]", 2)).Documents.Single().KararNo != Ecli ||
            Parse(Envelope(legalPrinciple, 1)).Documents.Count != 0 || Parse(Envelope("null", 0)).Total != 0)
            throw new InvalidOperationException("RIS legal principles and decision texts must retain separate ECLI identities.");

        Expect("source-changed", () => Parse(Envelope("[" + Document + "," + Document + "]", 2)));
        Expect("source-changed", () => Parse(Envelope(Document.Replace("ogd.ris.bka.gv.at", "malformed.invalid", StringComparison.Ordinal), 1)));
        Expect("source-changed", () => Parse(Envelope(Document.Replace("2025-06-30", "2025-06-29", StringComparison.Ordinal), 1)));
        var partial = Parse(Envelope("[" + string.Join(',', Enumerable.Repeat(legalPrinciple, 10)) + "]", 11));
        if (partial.TotalKnown || partial.IncompleteReason is null || partial.Documents.Count != 0)
            throw new InvalidOperationException("A bounded candidate page must expose an incomplete result.");
        Console.WriteLine("Austrian VwGH ECLI OK · docket and decision year · exact text and principle identity · bounded JSON and publisher attribution");
    }

    private static string Envelope(string references, int count) => $$"""
        {"OgdSearchResult":{"OgdDocumentResults":{"Hits":{"@pageNumber":"1","@pageSize":"10","#text":"{{count}}"},"OgdDocumentReference":{{references}} } } }
        """;

    private static SearchPage Parse(string body, string identifier = Ecli) =>
        EcliAtSearchClient.Parse(Encoding.UTF8.GetBytes(body), identifier, DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action call)
    {
        try { call(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected RIS error {code}.");
    }
}
