using System.IO.Compression;
using System.Text;
using AcikDava.HukukMcp;

internal static class TradeRemedyChecks
{
    internal static void Run()
    {
        var index = TradeRemedyDirectory.Index(true, TradeRemedyPhase.Measure, 1);
        var address = index.AbsoluteUri + "/filmasin";
        var selected = TradeRemedyDirectory.Read(index, Bytes($"""
            <main class="__zone"><div class="__header"><h2>Yürürlükteki Önlemler</h2></div>
             <div class="__content"><ul class="dizin-content">
               <li><a href="{address}"><h5>Tebliğ No:2023/6-Filmaşin-Tüm Ülkeler</h5></a></li>
               <li><a href="https://example.invalid/a"><h5>Tebliğ No:2023/7 - Plastik - Çin</h5></a></li>
             </ul></div></main>
            """), true).Cases.Single();
        if (selected.Number != "2023/6" || selected.Product != "Filmaşin" || selected.Countries != "Tüm Ülkeler" ||
            selected.Instrument != "safeguard")
            throw new Exception("The safeguard directory failed to keep product, origin and instrument separate.");
        var notices = TradeRemedyDirectory.ReadNotices(selected, Bytes("""
            <main class="__zone"><div class="__header"><h2>Tebliğ No:2023/6-Filmaşin-Tüm Ülkeler</h2></div>
             <div class="__content">
               <a href="https://www.resmigazete.gov.tr/eskiler/2023/11/20231103-13.htm">Soruşturma Açılış Tebliği (Tebliğ No:2023/6)</a>
               <a href="https://www.resmigazete.gov.tr/eskiler/2024/06/20240630-7.pdf">Korunma Önlemine İlişkin Karar (Karar Sayısı:8693)</a>
               <a href="https://www.resmigazete.gov.tr.evil.test/eskiler/2024/06/20240630-7.pdf">Korunma Önlemine İlişkin Karar (Karar Sayısı:8693)</a>
               <a href="https://www.resmigazete.gov.tr/eskiler/2023/11/20231203-13.htm">Soruşturma Açılış Tebliği (Tebliğ No:2023/6)</a>
             </div></main>
            """));
        if (!notices.Select(notice => notice.Kind).SequenceEqual(["opening-notice", "measure-decision"]) ||
            notices[1].Number != "8693")
            throw new Exception("Opening, measure, untrusted host and invalid archive path were conflated.");
        var chosen = TradeRemedySelection.Parse("önlem:2023/6 | tüm ülkeler")!;
        if (!chosen.Matches(selected, new()) || TradeRemedySelection.Parse("önlem:2023/6 | İran")!.Matches(selected, new()))
            throw new Exception("An exact country filter did not preserve the publisher's scope.");
        var html = Bytes("<html><body><div>3 Kasım 2023 CUMA</div><div>Sayı : 32358</div><div>TEBLİĞ</div>" +
            "<div>FİLMAŞİN İTHALATINDA KORUNMA ÖNLEMLERİNE İLİŞKİN TEBLİĞ (TEBLİĞ NO: 2023/6)</div></body></html>");
        var proof = TradeRemedyGazette.Verify(notices[0], html, selected.Product, default);
        if (proof.Issue != "32358" || proof.Sha256.Length != 64)
            throw new Exception("Official issue and document hash were not independently verified.");
        ExpectUnverified(() => TradeRemedyGazette.Verify(notices[0] with { ListedIssue = "32359" }, html, selected.Product, default));
        ExpectUnverified(() => TradeRemedyGazette.Verify(notices[0] with { Number = "2023/7" }, html, selected.Product, default));
        ExpectUnverified(() => TradeRemedyGazette.Verify(notices[0], html, "sentetik başka ürün", default));

        var workbookAddress = new Uri("https://ticaret.gov.tr/data/0123456789abcdef01234567/fixture.xlsx");
        var workbook = TradeRemedyWorkbook.Read(workbookAddress, Workbook(), TradeRemedyPhase.Measure);
        if (workbook is not [var row] || row.Instrument != "countervailing" ||
            row.ListedDay != new DateOnly(2022, 3, 6) || row.ListedIssue != "31770" ||
            row.Notice?.ListedIssue != "31770" || row.MeasureType != "definitive" || row.TariffCode is not null and not "")
            throw new Exception("Workbook authority, date, external Gazette cross-reference or formula exclusion failed.");
        Console.WriteLine("Trade remedies OK · case scope and instrument · bounded XLSX · verified Gazette identity");
    }

    private static void ExpectUnverified(Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == "identity-unverified") { return; }
        throw new Exception("Mismatching Gazette evidence was accepted.");
    }

    private static byte[] Workbook()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "xl/workbook.xml", """
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                  xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets><sheet name="Kesin Önl- Definitive Measures" r:id="rId1" /></sheets></workbook>
                """);
            Add(zip, "xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Target="worksheets/sheet1.xml" /></Relationships>
                """);
            Add(zip, "xl/worksheets/_rels/sheet1.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rel" TargetMode="External" Target="https://www.resmigazete.gov.tr/eskiler/2022/03/20220306-3.htm" /></Relationships>
                """);
            Add(zip, "xl/worksheets/sheet1.xml", """
                <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                   xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                 <sheetData>
                  <row r="1"><c r="B1" t="inlineStr"><is><t>T.C. TİCARET BAKANLIĞI</t></is></c></row>
                  <row r="2"><c r="A2" t="str"><v>DOSYA NO</v></c><c r="C2" t="str"><v>MADDE İSMİ</v></c><c r="F2" t="str"><v>ÜLKE</v></c></row>
                  <row r="3"><c r="A3" t="str"><v>NGS.195.02.2020</v></c><c r="C3" t="str"><v>Pet Filmler</v></c>
                    <c r="F3" t="str"><v>Hindistan</v></c><c r="H3" t="str"><v>2022/8</v></c><c r="I3"><v>44626</v></c>
                    <c r="J3"><v>31770</v></c><c r="M3" t="str"><v>SK</v></c><c r="E3" t="str"><f>HYPERLINK("https://example.invalid/")</f><v>untrusted formula cache</v></c></row>
                 </sheetData><hyperlinks><hyperlink ref="H3" r:id="rel"/></hyperlinks></worksheet>
                """);
        }
        return stream.ToArray();
    }

    private static void Add(ZipArchive archive, string path, string text)
    {
        using var stream = archive.CreateEntry(path).Open();
        stream.Write(Bytes(text));
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
}
