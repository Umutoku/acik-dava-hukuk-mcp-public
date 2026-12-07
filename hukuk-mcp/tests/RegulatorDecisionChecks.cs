using System.Text;
using System.IO.Compression;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class RegulatorDecisionChecks
{
    internal static void Run()
    {
        var btk = RegulatorCommunicationsIndex.Read(Encoding.UTF8.GetBytes("""
            <main>
              <h1>Kurul Kararları</h1>
              <div>
                <h3>Telekom tarifesi</h3>
                <div>
                  <div><span>Karar tarihi ve no</span><span>15.09.2026 - 2026/İK-THD/217</span></div>
                  <div><span>Yayım Tarihi</span><span>01.10.2026</span></div>
                  <div><span>Dosya</span><a href="/s3/web-btk-site/2026/sentetik.pdf">İndir</a></div>
                </div>
              </div>
            </main>
            """), new(RegulatorCommunicationsIndex.Index)).Single();
        var btkQuery = RegulatorDecisionSelector.Parse("btk", "2026/IK-THD/217") ??
            throw new InvalidOperationException("Normalized BTK number did not parse.");
        if (!btkQuery.Matches(btk, new(From: "2026-09-15", To: "2026-09-15")) ||
            btk.Number != "2026/İK-THD/217" || btk.PublishedOn != new DateOnly(2026, 10, 1))
            throw new InvalidOperationException("BTK reference or decision/publication dates were not preserved.");

        var banking = Encoding.UTF8.GetBytes("""
            <h2>Resmi Gazetede Yayımlanan Kurul Kararları</h2>
            <a class="mevzuatBaslik" href="/Mevzuat/DokumanGetir/23">(21.08.2025 - 11257) Sentetik karar</a>
            <a class="mevzuatBaslik" href="https://www.bddk.org.tr.example/Mevzuat/DokumanGetir/23">(21.08.2025 - 11257) Dış bağlantı</a>
            """);
        var decision = RegulatorBankingIndex.Read(banking, new(RegulatorBankingIndex.Gazette)).Single();
        Expect("source-changed", () => RegulatorBankingIndex.Read(banking, new(RegulatorBankingIndex.Institution)));
        var pdf = CreatePdf("11257");
        var verification = RegulatorDecisionDocument.Verify("bddk", decision, pdf, CancellationToken.None);
        if (!verification.HeaderVerified || verification.Sha256.Length != 64)
            throw new InvalidOperationException("Verified decision hash is missing.");
        Expect("identity-unverified", () => RegulatorDecisionDocument.Verify("bddk", decision, CreatePdf("11258"), CancellationToken.None));

        var energy = Encoding.UTF8.GetBytes("""
            {
              "State":1,"Type":1,"fId":14799,
              "model":[
                {"Title":"Tarife kararı","Number":"5707/2","Date":"30.07.2015","RgDate":"01.08.2015","RgNumber":"29432",
                 "FastAccessDetail":[{"IsFileType":1,"ContentType":8,"ContentId":"1qCdL22HPFo="}]},
                {"Title":"Yayımlanan Word","Number":"14013","Date":"11.12.2025",
                 "FastAccessDetail":[{"IsFileType":1,"ContentType":11,"ContentId":"PSv57PcCIfc="}]},
                {"Title":"Eksik künye","Number":"1234","Date":""}
              ]
            }
            """);
        var (rows, partial) = RegulatorEnergyIndex.Read(energy);
        if (!partial || rows.Count != 2 || rows[0].Number != "5707/2" || rows[0].GazetteIssue != "29432" ||
            rows[0].MediaType != "application/pdf" || rows[1].MediaType != RegulatorDecisionDocument.WordMediaType ||
            rows[1].Document.Host != OfficialBudgetHosts.EnergyAuthority)
            throw new InvalidOperationException("EPDK publication format or incomplete-series marker was lost.");
        Expect("source-changed", () => RegulatorEnergyIndex.Read(Encoding.UTF8.GetBytes("""{"State":1,"Type":1,"fId":1777,"model":[]}""")));
        var unreadable = new PdfDocumentBuilder();
        unreadable.AddPage(PageSize.A4);
        var imageOnlyProof = RegulatorDecisionDocument.Verify("epdk", rows[0], unreadable.Build(), CancellationToken.None);
        if (imageOnlyProof.HeaderVerified || imageOnlyProof.Sha256.Length != 64)
            throw new InvalidOperationException("An EPDK scan must retain only linked-attachment proof.");
        Expect("identity-unverified", () => RegulatorDecisionDocument.Verify("epdk", rows[0], pdf, CancellationToken.None));
        Expect("identity-unverified", () => RegulatorDecisionDocument.Verify("epdk", rows[0], "%PDF-broken"u8.ToArray(), CancellationToken.None));
        var word = RegulatorDecisionDocument.Verify("epdk", rows[1], CreateWord(), CancellationToken.None);
        if (!word.HeaderVerified || word.Sha256.Length != 64)
            throw new InvalidOperationException("The published EPDK Word header did not verify.");
        Console.WriteLine("Regulator decisions OK · BTK number and dates · BDDK publication series and mismatched PDF · EPDK tariff series and partial rows");
    }

    private static byte[] CreatePdf(string number)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        page.AddText("BANKACILIK DUZENLEME VE DENETLEME KURULU KARARI", 12, new PdfPoint(30, 700), font);
        page.AddText($"Karar Sayisi: {number} Karar Tarihi: 21.08.2025", 12, new PdfPoint(30, 680), font);
        return builder.Build();
    }

    private static byte[] CreateWord()
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        using (var writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open()))
            writer.Write("""
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>
                  <w:p><w:r><w:t>Enerji Piyasası Düzenleme Kurulu</w:t></w:r></w:p>
                  <w:p><w:r><w:t>Toplantı Tarihi: 11/12/2025</w:t></w:r></w:p>
                  <w:p><w:r><w:t>Karar Sıra No: 14013</w:t></w:r></w:p>
                </w:body></w:document>
                """);
        return bytes.ToArray();
    }

    private static void Expect(string code, Action operation)
    {
        try
        {
            operation();
        }
        catch (ResearchFailure failure) when (failure.Code == code)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
