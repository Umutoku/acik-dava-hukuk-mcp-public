using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using static AcikDava.HukukMcp.CivicPublicationRecords;

internal static class CivicPublicationChecks
{
    internal static void Run()
    {
        var source = CivicPublicationSearchClient.Sbb;
        CivicPublicationSearchClient.Validate(source, "2027", 1, new());
        Expect("invalid-query", () => CivicPublicationSearchClient.Validate(source, "../2027", 1, new()));
        Expect("unsupported-filter", () => CivicPublicationSearchClient.Validate(source, "2027", 2, new()));
        var directory = """
            <h1 class="entry-title">Yayınlarımız / Yıllık Programlar</h1><main id="main">
            <a href="/wp-content/uploads/2026/10/annual-2027.pdf">2027 Yılı Cumhurbaşkanlığı Yıllık Programı</a>
            <a href="https://example.invalid/wp-content/uploads/2026/10/not-official.pdf">2027 Yılı Programı</a>
            </main>
            """;
        var linked = CivicPublicationParsers.ProgrammeAddress(Bytes(directory), "2027");
        if (linked?.IdnHost != OfficialBudgetHosts.Sbb || linked.AbsolutePath != "/wp-content/uploads/2026/10/annual-2027.pdf" ||
            CivicPublicationParsers.ProgrammeAddress(Bytes(directory), "2020") is not null)
            throw new InvalidOperationException("SBB directory accepted an external link or lost the indexed edition.");
        Expect("source-changed", () => CivicPublicationParsers.ProgrammeAddress(Bytes("<h1>Başka bir sayfa</h1>"), "2027"));
        Expect("identity-unverified", () => CivicPublicationParsers.VerifyPdf(Programme, "2027",
            Pdf("2026 YILI CUMHURBASKANLIGI YILLIK PROGRAMI"), default));
        if (CivicPublicationParsers.VerifyPdf(Programme, "2027", Pdf("2027 YILI CUMHURBASKANLIGI YILLIK PROGRAMI"), default) is not
            { Hash.Length: 64, Verified: true, DecisionDate: null })
            throw new InvalidOperationException("SBB programme cover must verify the edition without inventing a decision date.");
        var gazette = """
            <div class="card-header">27 Ekim 2026 Tarihli ve 33413 Sayılı Resmî Gazete 1. Mükerrer</div>
            <div id="html-content"><div class="fihrist-item"><a href="https://www.resmigazete.gov.tr/eskiler/2026/10/20261027M1-1.pdf">
            –– 2027 Yılı Cumhurbaşkanlığı Yıllık Programının Onaylanması Hakkında Karar (Karar Sayısı: 11934)
            </a></div></div>
            """;
        var publicationDate = new DateOnly(2026, 10, 27);
        if (CivicPublicationParsers.ProgrammeApproval(Bytes(gazette), "2027", publicationDate, "33413", "11934")
            .AbsolutePath != "/eskiler/2026/10/20261027M1-1.pdf")
            throw new InvalidOperationException("The gazette attachment was not associated with the approval record.");
        Expect("identity-unverified", () => CivicPublicationParsers.ProgrammeApproval(
            Bytes(gazette.Replace("33413", "33414", StringComparison.Ordinal)), "2027", publicationDate, "33413", "11934"));
        Expect("identity-unverified", () => CivicPublicationParsers.ProgrammeApproval(
            Bytes(gazette.Replace("www.resmigazete.gov.tr", "example.invalid", StringComparison.Ordinal)),
            "2027", publicationDate, "33413", "11934"));

        var ballot = Pdf("T.C. YUKSEK SECIM KURULU", "Karar No: 2024/5", "3/1/2024 tarihinde oybirligi ile karar verildi.");
        if (CivicPublicationParsers.VerifyPdf(ElectionDecision, "2024/5", ballot, default) is not
            { Verified: true, DecisionDate: { Year: 2024, Month: 1, Day: 3 } })
            throw new InvalidOperationException("YSK confirmation must use the decision header and closing date.");
        Expect("identity-unverified", () => CivicPublicationParsers.VerifyPdf(ElectionDecision, "2024/6", ballot, default));
        CheckPublishedYskDecision();
        CheckYskGazette();
        var translation = Pdf("AVRUPA INSAN HAKLARI MAHKEMESI", "KABUL EDILEBILIRLIK HAKKINDA KARAR",
            "Basvuru no. 6783/18", "21 Ocak 2025 tarihinde");
        if (CivicPublicationParsers.VerifyPdf(TranslatedDecision, "6783/18", translation, default) is not
            { Verified: true, DecisionDate: { Year: 2025, Month: 1, Day: 21 } })
            throw new InvalidOperationException("The translation must preserve the actual court decision date.");
        Expect("identity-unverified", () => CivicPublicationParsers.VerifyPdf(TranslatedDecision, "6787/18", translation, default));
        var hudoc = """
            <rss><channel><title>ECHR HUDOC Search Feed</title><item>
            <title>UZUN AND OTHERS v. TÜRKİYE</title><link>https://hudoc.echr.coe.int/eng?i=001-242033</link>
            <description>6783/18;6787/18 - </description><pubDate>Tue, 21 Jan 2025 00:00:00 GMT</pubDate>
            </item></channel></rss>
            """;
        if (!CivicPublicationParsers.MatchesCourtFeed(Bytes(hudoc), "6783/18", new(2025, 1, 21)) ||
            CivicPublicationParsers.MatchesCourtFeed(Bytes(hudoc), "6783/18", new(2025, 1, 20)) ||
            CivicPublicationParsers.MatchesCourtFeed(Bytes(hudoc.Replace("001-242033", "001-242034", StringComparison.Ordinal)),
                "6783/18", new(2025, 1, 21)))
            throw new InvalidOperationException("The official decision match must bind the application, original link and date.");
        VerifyPolitical();
        Console.WriteLine("Civic publications OK · SBB edition and gazette · YSK decision · ministry translation · public AYM political metadata");
    }

    private static void CheckPublishedYskDecision()
    {
        const string query = "2026/109 | belge:58015403";
        const string number = "2026/109";
        CivicPublicationSearchClient.Validate(CivicPublicationSearchClient.Ysk, query, 1, new());
        if (YskPublishedDecision.Parse(query)?.Address.AbsoluteUri != "https://www.ysk.gov.tr/doc/karar/dosya/58015403/2026-109.pdf" ||
            YskPublishedDecision.Parse("2026/109 | belge:../58015403") is not null)
            throw new InvalidOperationException("YSK document locator must bind a typed numeric ID to the official PDF path.");

        var decision = "YUKSEK SECIM KURULU Karar No: 2026/109";
        var dated = "27/2/2026 tarihinde oy birligi ile karar verildi.";
        var annex = "EK NUFUS CETVELI";
        if (CivicPublicationParsers.VerifyPdf(ElectionDecision, number, PdfPages([decision], [dated], [annex]), default) is not
            { Hash.Length: 64, Verified: true, DecisionDate: { Year: 2026, Month: 2, Day: 27 } })
            throw new InvalidOperationException("YSK decision date may precede published annexes.");
        Expect("identity-unverified", () => CivicPublicationParsers.VerifyPdf(ElectionDecision, number,
            PdfPages([decision], [dated], ["28/2/2026 tarihinde oy birligi ile karar verildi."]), default));
        Expect("identity-unverified", () => CivicPublicationParsers.VerifyPdf(ElectionDecision, number,
            PdfPages([decision], ["27/2/2025 tarihinde oy birligi ile karar verildi."]), default));
    }

    private static void CheckYskGazette()
    {
        const string source = CivicPublicationSearchClient.Ysk;
        CivicPublicationSearchClient.Validate(source, "2026/109 | 2026-03-03", 1, new());
        CivicPublicationSearchClient.Validate(source, "yayım: 2026-03-03", 1, new());
        Expect("invalid-query", () => CivicPublicationSearchClient.Validate(source, "2026/109 | 20260303", 1, new()));
        Expect("invalid-query", () => CivicPublicationSearchClient.Validate(source, "yayım: 20260303", 1, new()));
        const string gazette = """
            <p>3 Mart 2026 Tarihli ve 33185 Sayılı Resmî Gazete</p>
            <p><a href="20260303-4.pdf">–– Yüksek Seçim Kurulunun 27/2/2026 Tarihli ve 2026/109 Sayılı Kararı</a></p>
            """;
        var document = Read(gazette).Documents.Single();
        if (document is not { DecisionDate: "2026-02-27", Sha256.Length: 0 } ||
            document.Details?["gazettePublishedOn"] != "2026-03-03" || document.Details["gazetteIssue"] != "33185" ||
            document.Details["indexSha256"].Length != 64)
            throw new InvalidOperationException("YSK Gazette identity and dates must be verified separately.");
        if (Read(gazette.Replace("2026/109", "2026/1090", StringComparison.Ordinal)).Total != 0)
            throw new InvalidOperationException("YSK Gazette number matching must be exact.");
        Expect("source-changed", () => Read(gazette.Replace("20260303-4.pdf", "https://example.invalid/20260303-4.pdf", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(gazette.Replace("20260303-4.pdf", "20260304-4.pdf", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(gazette.Replace("3 Mart", "4 Mart", StringComparison.Ordinal)));

        var additional = """<p><a href="20260303-5.pdf">Yüksek Seçim Kurulunun 2/3/2026 Tarihli ve 2026/110 Sayılı Kararı</a></p>""";
        var results = Read(gazette + additional, number: null);
        if (results.Total != 2 || results.HasMore != false ||
            !results.Documents.Select(record => record.KararNo).SequenceEqual(["2026/109", "2026/110"]) ||
            results.Documents.Select(record => record.Details!["indexSha256"]).Distinct().Count() != 1)
            throw new InvalidOperationException("The verified main Gazette index must list each standalone YSK decision in the issue.");
        Expect("source-changed", () => Read(gazette + additional.Replace("2026/110", "2026/109", StringComparison.Ordinal), number: null));
        var withAnnex = Read(gazette.Replace("Sayılı Kararı", "Sayılı Kararı ve Eki 136 Sayılı Genelge",
            StringComparison.Ordinal)).Documents.Single();
        if (withAnnex.Details?["annexIncluded"] != "true" || withAnnex.Text.Length != 0)
            throw new InvalidOperationException("A single Gazette entry for a YSK decision and its annex must return metadata only.");

        const string secondEdition = """
            <div class="preview-title">10 Mart 2023 Tarihli ve 32128 Sayılı Resmî Gazete 2. Mükerrer <a>PDF Görüntüle</a></div>
            <div id="html-content"><div class="fihrist-item">
                <a href="https://www.resmigazete.gov.tr/eskiler/2023/03/20230310M2-1.pdf">
                    –– Yüksek Seçim Kurulunun 10/03/2023 Tarihli ve 2023/90 Sayılı Kararı
                </a>
            </div></div>
            """;
        var supplemental = ReadSupplement(secondEdition).Documents.Single();
        if (supplemental is not { KararNo: "2023/90", DecisionDate: "2023-03-10" } ||
            supplemental.Details?["gazetteSupplement"] != "2" || supplemental.Details["gazetteIssue"] != "32128")
            throw new InvalidOperationException("The decision and edition must match in the official supplement index.");
        Expect("source-changed", () => ReadSupplement(secondEdition.Replace("2. Mükerrer", "1. Mükerrer", StringComparison.Ordinal)));
        Expect("source-changed", () => ReadSupplement(secondEdition.Replace("20230310M2-1", "20230310M1-1", StringComparison.Ordinal)));
        Expect("unsupported-filter", () => CivicPublicationSearchClient.Validate("ysk", "2024/5", 1, new(Supplement: 2)));
        Expect("unsupported-filter", () => CivicPublicationSearchClient.Validate("ysk", "yayım: 2023-03-10", 1, new(Supplement: 21)));
        using var searchInput = System.Text.Json.JsonDocument.Parse(
            """{"source":"ysk","query":"yayım: 2023-03-10","filters":{"supplement":2}}""");
        if (SearchRequest.Parse(searchInput.RootElement).Filters.Supplement != 2)
            throw new InvalidOperationException("The public search contract must accept a YSK Gazette supplement filter.");

        static SearchPage Read(string html, string? number = "2026/109") =>
            YskGazetteSearchClient.Parse(Bytes(html), number, new(2026, 3, 3), DateTimeOffset.UnixEpoch);
        static SearchPage ReadSupplement(string html) =>
            YskGazetteSearchClient.Parse(Bytes(html), null, new(2023, 3, 10), DateTimeOffset.UnixEpoch, supplement: 2);
    }

    private static void VerifyPolitical()
    {
        var payload = """
            {"total":1,"data":[{"kararTipi":"SiyasiParti","id":"cca395a7-6ffb-4093-aed4-152cb6707839",
            "kararNo":"2026/63","esasNo":"2023/87","kararTarihi":"2026-03-26",
            "resmiGazeteTarihi":"2026-10-16","resmiGazeteSayisi":33402,"kararTuruLabel":"Siyasi Parti Mali Denetim",
            "kararSonucuDosyaSonucuLabel":"Test sonucu","gizlilik":false,"icerik":"<p>Unselected body</p>"}]}
            """;
        var now = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        var row = CivicPoliticalDecisions.Read(Bytes(payload), "2026/63", "2023/87", now).Documents.Single();
        if (row is not { EsasNo: "2023/87", KararNo: "2026/63", DecisionDate: "2026-03-26", Text.Length: 0 } ||
            row.Details?["gazetteIssue"] != "33402" || row.Details["gazettePublishedOn"] != "2026-10-16" ||
            row.Details["caseType"] != "Siyasi Parti Mali Denetim" || new Uri(row.Url).IdnHost != OfficialBudgetHosts.AymPolitical)
            throw new InvalidOperationException("Political decision, release date and public metadata must be bound independently.");
        Expect("identity-unverified", () => CivicPoliticalDecisions.Read(Bytes(payload), "2026/62", null, now));
        if (CivicPoliticalDecisions.Read(Bytes(payload.Replace("false", "true", StringComparison.Ordinal)),
            "2026/63", null, now).Documents.Count != 0)
            throw new InvalidOperationException("A restricted political decision became visible.");
    }

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static byte[] Pdf(params string[] lines) => PdfPages(lines);

    private static byte[] PdfPages(params string[][] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var lines in pages)
        {
            var page = builder.AddPage(PageSize.A4);
            for (var index = 0; index < lines.Length; index++)
                page.AddText(lines[index], 12, new PdfPoint(30, 700 - index * 16), font);
        }
        return builder.Build();
    }

    private static void Expect(string code, Action operation)
    {
        try
        {
            operation();
        }
        catch (ResearchFailure error) when (error.Code == code)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
