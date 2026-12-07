using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class IndustryPublicationChecks
{
    private const string Decision = """
        <main><article><h6>Kurul Kararları</h6><table class="has-icon"><tbody>
          <tr><td><a href="https://seddk.gov.tr/UploadContent/Documents/karar.pdf">26.11.2025 tarih ve 1399 sayılı Kurul Kararı</a></td><td>27.11.2025</td></tr>
          <tr><td><a href="https://seddk.gov.tr.example/UploadContent/Documents/sahte.pdf">1399 sayılı Kurul Kararı</a></td><td>26.11.2025</td></tr>
        </tbody></table></article></main>
        """;

    private const string GeographicRecord = """
        <main><h1>Sentetik Coğrafi İşaret</h1><dl>
          <div><dt>Dosya Numarası</dt><dd>C2020/440</dd></div>
          <div><dt>Tescil Numarası</dt><dd>902</dd></div>
          <div><dt>Tescil Tarihi</dt><dd>23 Eylül 2021</dd></div>
          <div><dt>Durum</dt><dd>Tescilli</dd></div>
          <div><dt>Adres</dt><dd>Sentetik özel alan</dd></div>
        </dl></main>
        """;

    private const string Bulletin = """
        {"success":true,"payload":{"data":[{
          "title":"233","publish_at":"2026-11-16T10:00:00Z",
          "meta":{"description":"16.11.2026 tarih ve 233 sayılı Resmi Coğrafi İşaret ve Geleneksel Ürün Adı Bülteni"},
          "categories":[{"name":"cografi-isaret-ve-geleneksel-urun"}],
          "media":[{"slug":"236acaf9-c447-4720-9d9e-0cd5677cb56d"}]}],
          "mode":"all","total":11,"page":2,"pages":2,"pageSize":10}}
        """;

    private const string LegacyDesignBulletin = """
        {"success":true,"payload":{"data":[
          {"title":"259","publish_at":"2016-12-22T11:53:15Z","meta":{"description":"259 Sayılı Resmi Endüstriyel Tasarım Bülteni"},
           "categories":[{"name":"tasarim"}],"media":[{"slug":"94ed9d7d-8f71-45e7-b394-a8dba410b146"}]}],
          "mode":"all","total":1,"page":1,"pages":1,"pageSize":10}}
        """;

    internal static void Run()
    {
        if (OfficialBudgetHosts.Resolve(new("https://seddk.gov.tr")) != OfficialBudgetHosts.SeddkAlias ||
            OfficialBudgetHosts.Resolve(new("https://webim.turkpatent.gov.tr")) != OfficialBudgetHosts.TurkPatentFiles ||
            OfficialBudgetHosts.Resolve(new("https://ci.turkpatent.gov.tr")) != OfficialBudgetHosts.TurkPatentRegistry)
            throw new InvalidOperationException("Institutional destinations did not keep independent hostname budgets.");

        var selector = IndustryPublicationQuery.Parse("seddk", "1399") ?? throw new InvalidOperationException("SEDDK query missing.");
        var decision = SeddkPublicationIndex.Read(Bytes(Decision), selector.Series).Single();
        if (decision.Number != "1399" || decision.Date != new DateOnly(2025, 11, 26) || decision.ListedDate != new DateOnly(2025, 11, 27) ||
            !selector.Matches(decision, new(From: "2025-11-26", To: "2025-11-26")))
            throw new InvalidOperationException("SEDDK decision title and listing dates were not distinguished.");
        const string header = "Sigortacilik ve Ozel Emeklilik Duzenleme ve Denetleme Kurulunun 26/11/2025 tarih ve";
        var verified = IndustryPublicationDocument.Verify(IndustryPublicationKind.SeddkDecision, decision,
            MakePdf(header, "1399 sayili karariyla"), CancellationToken.None);
        if (!verified.HeaderVerified || verified.Sha256.Length != 64)
            throw new InvalidOperationException("SEDDK exact decision lacked official proof.");
        Expect("identity-unverified", () => IndustryPublicationDocument.Verify(IndustryPublicationKind.SeddkDecision, decision,
            MakePdf(header, "1398 sayili karariyla"), CancellationToken.None));

        var bulletins = TurkPatentPublicationIndex.Read(Bytes(Bulletin), 2);
        if (bulletins.Total != 11 || bulletins.Pages != 2 || !bulletins.AllRowsVerified ||
            bulletins.Rows.Single() is not { Series: "cografi-isaret", Number: "233", FileSize: null } entry ||
            entry.Address.AbsoluteUri != "https://webim.turkpatent.gov.tr/file/236acaf9-c447-4720-9d9e-0cd5677cb56d")
            throw new InvalidOperationException("TÜRKPATENT lost bulletin pagination, identity or the official PDF address.");
        var dated = IndustryPublicationQuery.Parse("turkpatent", "cografi-isaret:2021-11-01")!;
        var archive = TurkPatentPublicationIndex.Address(dated, new(), 2);
        if (archive.AbsoluteUri != TurkPatentPublicationIndex.ArchiveUrl +
            "?locale=tr&category=cografi-isaret-ve-geleneksel-urun&title=&date=2021-11-15T12%3A00%3A00.000Z&mode=all&page=2")
            throw new InvalidOperationException("TÜRKPATENT did not map the public archive month and page.");
        var number = IndustryPublicationQuery.Parse("turkpatent", "patent:2026/11")!;
        if (!TurkPatentPublicationIndex.Address(number, new(), 1).Query.Contains("title=2026_11&", StringComparison.Ordinal))
            throw new InvalidOperationException("TÜRKPATENT did not map a patent year and number to its archive syntax.");
        if (TurkPatentPublicationIndex.Read(Bytes("""{"success":true,"payload":{"mode":"all","data":[],"total":0,"page":1,"pages":0,"pageSize":10}}"""), 1)
            .Rows.Count != 0)
            throw new InvalidOperationException("TÜRKPATENT turned a verified empty archive response into a result.");
        Expect("source-changed", () => TurkPatentPublicationIndex.Read(Bytes(Bulletin), 1));
        Expect("source-changed", () => TurkPatentPublicationIndex.Read(Bytes(Bulletin.Replace("2026-11-16T", "2026-11-17T", StringComparison.Ordinal)), 2));
        Expect("source-changed", () => TurkPatentPublicationIndex.Read(Bytes(Bulletin.Replace("236acaf9-c447-4720-9d9e-0cd5677cb56d",
            "https://invalid.example/probe.pdf", StringComparison.Ordinal)), 2));
        CheckLegacyDesignIndex();
        var address = new Uri(IndustryPublicationSeries.GeographicDetail + "3069");
        var registration = TurkPatentGeographicRegistry.Read(Bytes(GeographicRecord), address, "3069");
        if (registration.Number != "902" || registration.RecordId != "3069" || registration.ApplicationNumber != "C2020/440" ||
            registration.Date != new DateOnly(2021, 9, 23) || IndustryPublicationQuery.Parse("turkpatent", "sicil:../3069") is not null)
            throw new InvalidOperationException("TÜRKPATENT geographic record identity was mixed with its filing or portal route.");
        Expect("unsupported-filter", () => IndustryPublicationSearchClient.Validate("turkpatent", "marka:505", 2, new()));
        IndustryPublicationSearchClient.Validate("turkpatent", "cografi-isaret:bülten", 2, new());
        CheckLocalBulletinCover();
        Console.WriteLine("Industry publications OK · publisher host isolation · board PDF identity · bulletin date and series · registry field allowlist");
    }

    private static void CheckLegacyDesignIndex()
    {
        var issue = TurkPatentPublicationIndex.Read(Bytes(LegacyDesignBulletin), 1).Rows.Single();
        var dateQuery = IndustryPublicationQuery.Parse("turkpatent", "tasarim:2016-12-22")!;
        if (issue is not { Number: "259", PublicationDateProof: "official-archive-publish-at" } ||
            !dateQuery.Matches(issue, new(From: "2016-12-22", To: "2016-12-22")) ||
            dateQuery.Matches(issue, new(To: "2016-12-21")))
            throw new InvalidOperationException("Historic design indexes must preserve the provenance of the structured publisher date.");

        Expect("source-changed", () => TurkPatentPublicationIndex.Read(Bytes(LegacyDesignBulletin.Replace("2016-12-22", "2017-12-22",
            StringComparison.Ordinal)), 1));
        Expect("source-changed", () => TurkPatentPublicationIndex.Read(Bytes(LegacyDesignBulletin.Replace("2016-12-22T11:53:15", "9999-12-31T23:59:59",
            StringComparison.Ordinal)), 1));
        Expect("source-changed", () => TurkPatentPublicationIndex.Read(Bytes(LegacyDesignBulletin.Replace("259 Sayılı", "21.12.2016 tarih ve 259 Sayılı",
            StringComparison.Ordinal)), 1));
        Expect("source-changed", () => TurkPatentPublicationIndex.Read(Bytes(LegacyDesignBulletin.Replace("Endüstriyel Tasarım", "Marka",
            StringComparison.Ordinal)), 1));
    }

    private static void CheckLocalBulletinCover()
    {
        var directory = Directory.CreateTempSubdirectory("hukuk-mcp-turkpatent-");
        try
        {
            var path = Path.Combine(directory.FullName, "bulletin.pdf");
            var bytes = MakePdf("TURK PATENT VE MARKA KURUMU TASARIM BULTENI", "Sayi: 496 Yayim Tarihi: 09.11.2026");
            File.WriteAllBytes(path, bytes);
            string[] query = ["turkpatent-bulletin-preview", "--approve-pdf", path, "--series", "tasarim", "--issue", "496",
                "--published-on", "2026-11-09"];
            var result = TurkPatentBulletinPreview.Preview(query);
            if (result is not { Proof: "approved-local-bulletin-cover", Issue: "496", Series: "tasarim",
                    PublishedOn: { Year: 2026, Month: 11, Day: 9 } } || result.FileBytes != bytes.Length ||
                result.Sha256 != Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)))
                throw new InvalidOperationException("TÜRKPATENT local bulletin metadata and SHA-256 must bind the approved PDF.");
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. query[..4], "marka", .. query[5..]]));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. query[..6], "497", .. query[7..]]));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. query[..8], "2026-11-10"]));
            Expect("invalid-parameters", () => TurkPatentBulletinPreview.Preview([.. query[..2], "bulletin.pdf", .. query[3..]]));
            File.WriteAllBytes(path, MakeIllustratedDesignPdf("TURK PATENT VE MARKA KURUMU BASKANLIGINDAN ILAN OLUNMUSTUR"));
            if (TurkPatentBulletinPreview.Preview(query).Issue != "496")
                throw new InvalidOperationException("The illustrated design bulletin did not use its verified third-page contents.");
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. query[..4], "marka", .. query[5..]]));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. query[..6], "497", .. query[7..]]));
            File.WriteAllBytes(path, MakeIllustratedDesignPdf("DOGRULANMAMIS DUYURU"));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview(query));
            File.WriteAllBytes(path, MakePdf("TURK PATENT VE MARKA KURUMU RESMI MARKA BULTENI", "Sayi 505 Yayin Tarihi 27/11/2026"));
            var trademark = TurkPatentBulletinPreview.Preview([.. query[..4], "marka", "--issue", "505", "--published-on", "2026-11-27"]);
            if (trademark is not { Issue: "505", Series: "marka" })
                throw new InvalidOperationException("TÜRKPATENT local bulletin must distinguish trademark from design.");
            const string trademarkFooter = "____2026/502 Resmi Marka Bulteni Turk Patent ve Marka Kurumu Yayin Tarihi : 12.10.2026 7";
            string[] illustratedTrademark = [.. query[..4], "marka", "--issue", "502", "--published-on", "2026-10-12"];
            File.WriteAllBytes(path, MakeIllustratedTrademarkPdf(trademarkFooter));
            if (TurkPatentBulletinPreview.Preview(illustratedTrademark) is not { Issue: "502", Series: "marka" })
                throw new InvalidOperationException("The illustrated trademark bulletin must bind the cover to the numbered publisher footer.");
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. illustratedTrademark[..4], "tasarim", .. illustratedTrademark[5..]]));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. illustratedTrademark[..6], "503", .. illustratedTrademark[7..]]));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview([.. illustratedTrademark[..8], "2026-10-13"]));
            File.WriteAllBytes(path, MakeIllustratedTrademarkPdf(trademarkFooter.Replace("2026/502", "2025/502", StringComparison.Ordinal)));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview(illustratedTrademark));
            File.WriteAllBytes(path, MakeIllustratedTrademarkPdf(trademarkFooter.Replace("Turk Patent ve Marka Kurumu", "Yayinci", StringComparison.Ordinal)));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview(illustratedTrademark));
            File.WriteAllBytes(path, MakeIllustratedTrademarkPdf(trademarkFooter.Replace("12.10.2026", "13.10.2026", StringComparison.Ordinal)));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview(illustratedTrademark));
            File.WriteAllBytes(path, MakePdf("TURK PATENT ENSTITUSU ENDUSTRIYEL TASARIM BULTENI", "Sayi 259 Yayim Tarihi 22.12.2016"));
            var historic = TurkPatentBulletinPreview.Preview([.. query[..6], "259", "--published-on", "2016-12-22"]);
            if (historic is not { Series: "tasarim", Issue: "259" })
                throw new InvalidOperationException("The former patent institute name must work on a dated historical design issue.");
            File.WriteAllBytes(path, MakePdf("TURK PATENT ENSTITUSU TASARIM BULTENI", "Sayi 496 Yayim Tarihi 09.11.2026"));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview(query));
            File.WriteAllBytes(path, MakePdf("TURK PATENT VE MARKA KURUMU TASARIM BULTENI", "Sayi 496 Sayi 497 Yayim Tarihi 09.11.2026"));
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview(query));
            File.WriteAllText(path, "not a PDF");
            Expect("identity-unverified", () => TurkPatentBulletinPreview.Preview(query));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static byte[] MakePdf(string first, string second)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        page.AddText(first, 10, new PdfPoint(24, 740), font);
        page.AddText(second, 10, new PdfPoint(24, 720), font);
        return builder.Build();
    }

    private static byte[] MakeIllustratedDesignPdf(string publisherEntry)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var cover = builder.AddPage(PageSize.A4);
        cover.AddText("Sayi 496 Yayim Tarihi 09.11.2026", 10, new PdfPoint(24, 740), font);
        builder.AddPage(PageSize.A4);
        var contents = builder.AddPage(PageSize.A4);
        contents.AddText("ICINDEKILER", 10, new PdfPoint(24, 740), font);
        contents.AddText("TASARIM BULTENI SIRALI LISTESI", 10, new PdfPoint(24, 720), font);
        contents.AddText(publisherEntry, 10, new PdfPoint(24, 700), font);
        return builder.Build();
    }

    private static byte[] MakeIllustratedTrademarkPdf(string footer)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var cover = builder.AddPage(PageSize.A4);
        cover.AddText("Sayi 502 Yayim Tarihi 12.10.2026", 10, new PdfPoint(24, 740), font);
        builder.AddPage(PageSize.A4);
        var contents = builder.AddPage(PageSize.A4);
        contents.AddText("ICINDEKILER", 10, new PdfPoint(24, 740), font);
        contents.AddText("Resmi Marka Bulteninde Yayinlanan Uluslararasi Kodlar ve Aciklamalari", 10, new PdfPoint(24, 720), font);
        contents.AddText("Marka Bulteni Serhleri", 10, new PdfPoint(24, 700), font);
        for (var number = 4; number <= 6; number++)
            builder.AddPage(PageSize.A4);
        var codes = builder.AddPage(PageSize.A4);
        codes.AddText("Resmi Marka Bulteninde Yayinlanan Uluslararasi Kodlar ve Aciklamalari", 10, new PdfPoint(24, 740), font);
        codes.AddText(footer, 8, new PdfPoint(24, 36), font);
        return builder.Build();
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static void Expect(string code, Action operation)
    {
        try { operation(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
