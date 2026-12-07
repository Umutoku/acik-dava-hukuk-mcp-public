using System.Text;
using AcikDava.HukukMcp;

internal static class EuropeanPublicationChecks
{
    internal static void Run()
    {
        CheckCellar();
        CheckTed();
        Console.WriteLine("European publications OK · CELLAR CELEX, ELI, language and dated manifestation · TED publication, CPV, location, type and date");
    }

    private static void CheckCellar()
    {
        var locator = CellarLegalPublication.ParseQuery("https://data.europa.eu/eli/reg/2016/679/2016-05-04 | FRA");
        if (locator is not { Celex: "02016R0679-20160504", Language: "FRA", Version: "2016-05-04" } ||
            CellarLegalPublication.ParseQuery("CELEX:32016R0679") is not { Language: "ENG", Version: null } ||
            !Uri.UnescapeDataString(CellarLegalPublication.GraphAddress(locator).Query)
                .Contains("/authority/language/FRA", StringComparison.Ordinal))
            throw new InvalidOperationException("CELLAR did not bind the versioned ELI, CELEX and language.");

        Expect("invalid-query", () => CellarLegalPublication.ParseQuery("reg/2016/679/2016-02-30 | FRA"));
        Expect("invalid-query", () => CellarLegalPublication.ParseQuery("32016R0679 | TUR"));
        Expect("invalid-query", () => CellarLegalPublication.ParseQuery("02016R0679-20160230"));
        Expect("unsupported-filter", () => EuropeanPublicationSearchClient.Validate(
            EuropeanPublicationSearchClient.LegislationSource, "32016R0679", 2, new()));

        const string payload = """
            {"results":{"bindings":[{
              "celex":{"type":"uri","value":"http://publications.europa.eu/resource/celex/02016R0679-20160504"},
              "lang":{"type":"uri","value":"http://publications.europa.eu/resource/authority/language/FRA"},
              "date":{"type":"literal","value":"2016-05-04"},
              "title":{"type":"literal","value":"Règlement d'essai"},
              "eli":{"type":"literal","value":"http://data.europa.eu/eli/reg/2016/679/2016-05-04"},
              "item":{"type":"uri","value":"http://publications.europa.eu/resource/cellar/00000000-0000-0000-0000-000000000000.0021.03/DOC_1"}
              }]}}
            """;
        var item = CellarLegalPublication.ReadPublication(locator, Bytes(payload)) ??
            throw new InvalidOperationException("The fixture manifestation was not identified.");
        if (item.Item.Scheme != "https" || item.Eli != "https://data.europa.eu/eli/reg/2016/679/2016-05-04")
            throw new InvalidOperationException("CELLAR item URI did not remain on the official HTTPS host.");
        Expect("source-changed", () => CellarLegalPublication.ReadPublication(locator, Bytes(
            payload.Replace("http://publications.europa.eu/resource/cellar/", "https://untrusted.example/resource/cellar/"))));
        Expect("source-changed", () => CellarLegalPublication.ReadPublication(locator, Bytes(
            payload.Replace("/authority/language/FRA", "/authority/language/ENG"))));
        Expect("source-changed", () => CellarLegalPublication.ReadPublication(locator, Bytes(
            payload.Replace("/eli/reg/2016/679/2016-05-04", "/eli/reg/2016/680/2016-05-04"))));
        const string opening = """
            <html xmlns="http://www.w3.org/1999/xhtml"><head><title>Règlement d'essai</title></head><body>
            <p class="reference">02016R0679 — FR — 04.05.2016 — 000.002</p><p>
            """;
        var xhtml = opening + new string('é', 25000) + "</p></body></html>";
        var read = CellarLegalPublication.ReadText(locator, item, Bytes(xhtml), DateTimeOffset.UnixEpoch, default);
        if (read is not { Text.Length: > 1000 and <= 24000, Sha256.Length: 64 } ||
            read.Details?["textScope"] != "bounded-excerpt" || read.Details["edition"] != "dated-consolidation")
            throw new InvalidOperationException("CELLAR did not mark and bound the extracted dated text.");
        Expect("source-changed", () => CellarLegalPublication.ReadText(locator, item,
            Bytes(xhtml.Replace("04.05.2016", "04.06.2016")), DateTimeOffset.UnixEpoch, default));
        Expect("source-changed", () => CellarLegalPublication.ReadText(locator, item,
            Bytes(xhtml.Replace("— FR —", "— EN —")), DateTimeOffset.UnixEpoch, default));
        Expect("source-changed", () => CellarLegalPublication.ReadText(locator, item,
            Bytes(xhtml.Replace("</body>", "<form></form></body>")), DateTimeOffset.UnixEpoch, default));
    }

    private static void CheckTed()
    {
        const string query = "pubno:70919-2026 | cpv:72000000 | country:BEL | type:cn-standard";
        var filters = new SearchFilters(From: "2026-01-30", To: "2026-01-30");
        var locator = TedPublicationSearch.ParseQuery(query, filters);
        if (locator.ExpertQuery() != "publication-number = 70919-2026 AND classification-cpv = 72000000 AND " +
            "place-of-performance = BEL AND notice-type = cn-standard AND publication-date = 20260130")
            throw new InvalidOperationException("TED structured filters produced an unexpected expert query.");

        Expect("invalid-query", () => TedPublicationSearch.ParseQuery("cpv:72000000 OR 0", new()));
        Expect("invalid-query", () => TedPublicationSearch.ParseQuery("country:BEL | country:FRA", new()));
        Expect("invalid-query", () => TedPublicationSearch.ParseQuery("*", new()));
        Expect("unsupported-filter", () => EuropeanPublicationSearchClient.Validate(
            EuropeanPublicationSearchClient.TedSource, query, 1, filters with { Court = "test" }));

        const string payload = """
            {"notices":[{"publication-number":"70919-2026","publication-date":"2026-01-30+01:00",
            "classification-cpv":["72000000","72600000","72000000"],"place-of-performance":["BEL","BEL"],
            "notice-type":"cn-standard","notice-title":{"eng":"Synthetic notice"},"links":{}}],
            "totalNoticeCount":1,"timedOut":false}
            """;
        var page = TedPublicationSearch.ReadNotices(locator, Bytes(payload), 1, DateTimeOffset.UnixEpoch);
        var result = page.Documents.Single();
        if (result is not { KararNo: "70919-2026", DecisionDate: "2026-01-30", Text.Length: 0 } ||
            result.Details?["countryOfPerformance"] != "BEL" || result.Details["cpv"] != "72000000,72600000" ||
            result.Details["noticeType"] != "cn-standard" || page.Total != 1 ||
            result.Url != "https://ted.europa.eu/en/notice/-/detail/70919-2026")
            throw new InvalidOperationException("TED returned incorrect filters, source, publication date or metadata.");
        Expect("source-changed", () => TedPublicationSearch.ReadNotices(locator,
            Bytes(payload.Replace("72000000", "71000000")), 1, DateTimeOffset.UnixEpoch));
        Expect("source-changed", () => TedPublicationSearch.ReadNotices(locator,
            Bytes(payload.Replace("2026-01-30", "2026-01-31")), 1, DateTimeOffset.UnixEpoch));
        Expect("timeout", () => TedPublicationSearch.ReadNotices(locator,
            Bytes(payload.Replace("false", "true")), 1, DateTimeOffset.UnixEpoch));
    }

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Missing European publication guard " + code);
    }
}
