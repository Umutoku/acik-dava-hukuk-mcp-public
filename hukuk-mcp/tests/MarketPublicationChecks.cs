using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class MarketPublicationChecks
{
    internal static void Run()
    {
        var circulars = new Uri(MarketPublicationAddresses.TspbCirculars);
        var source = MarketPublicationSearchClient.Tspb;
        var query = MarketPublicationQuery.Parse(source, "genelge:58")!;
        var raw = """
            <div class="kartlar genelgeler">
              <a class="kart-liste" href="/genelgeler/yayin/"><div class="sol">
                <div>Genelge 58</div><div>Yönerge değişikliği</div><div class="tarih"><span>Genelge 58</span>1 Nisan 2026</div>
              </div></a>
              <a class="kart-liste" href="https://example.invalid/genelgeler/ag-disinda/"><div class="sol">
                <div>Genelge 59</div><div>Uzak bağlantı</div><div class="tarih"><span>Genelge 59</span>2 Nisan 2026</div>
              </div></a>
            </div>
            """;
        var result = MarketPublicationDirectoryReader.ReadTspb(Bytes(raw), circulars, query.Kind);
        var selected = result.Rows.Single();
        if (!result.Bounded || selected.IsoDate != "2026-04-01" || !query.Matches(selected, new SearchFilters()) ||
            query.Matches(selected, new SearchFilters(From: "2026-04-02")))
            throw new InvalidOperationException("The TSPB fixture did not preserve source and date boundaries.");
        var detail = """<h1>Yönerge değişikliği</h1><a class="pdf-indir" href="/wp-content/uploads/2026/04/test.pdf">PDF</a>""";
        if (MarketPublicationDirectoryReader.TspbDocument(Bytes(detail), selected)?.AbsolutePath !=
            "/wp-content/uploads/2026/04/test.pdf")
            throw new InvalidOperationException("The TSPB public attachment link was lost.");
        var titledDetail = $"""
            <link rel="canonical" href="{selected.Address}"><title>Yönerge değişikliği · Türkiye Sermaye Piyasaları Birliği</title>
            <a class="pdf-indir" href="/wp-content/uploads/2026/04/test.pdf">PDF</a>
            """;
        if (MarketPublicationDirectoryReader.TspbDocument(Bytes(titledDetail), selected) is null)
            throw new InvalidOperationException("The TSPB canonical article proof could not replace a missing heading.");
        Expect("identity-unverified", () => MarketPublicationDirectoryReader.TspbDocument(
            Bytes(detail.Replace("Yönerge değişikliği", "Başka belge", StringComparison.Ordinal)), selected));
        Expect("identity-unverified", () => MarketPublicationDirectoryReader.TspbDocument(
            Bytes(detail.Replace("href=\"/", "href=\"https://example.invalid/", StringComparison.Ordinal)), selected));
        Expect("source-changed", () => MarketPublicationDirectoryReader.ReadTspb(
            Bytes("<h1>Geçici hata</h1>"), circulars, query.Kind));

        var consistent = Pdf("Istanbul, 1 Nisan 2026", "GENEL GE No: 58", "Yayin basligi");
        if (MarketPublicationPdf.VerifyTspb(query.Kind, selected, consistent, default) is not
            { HeaderVerified: true, Sha256.Length: 64 })
            throw new InvalidOperationException("TSPB circular did not produce a SHA-256 receipt.");
        if (MarketPublicationPdf.VerifyTspb(MarketPublicationKind.GeneralLetter, selected, Pdf(), default) is not
            { HeaderVerified: false, Sha256.Length: 64 })
            throw new InvalidOperationException("The scanned TSPB general letter must retain only linked-attachment proof.");
        Expect("identity-unverified", () => MarketPublicationPdf.VerifyTspb(query.Kind, selected,
            Pdf("Istanbul, 2 Nisan 2026", "GENEL GE No: 58"), default));
        Expect("identity-unverified", () => MarketPublicationPdf.VerifyTspb(MarketPublicationKind.GeneralLetter, selected,
            consistent, default));

        var spkSource = MarketPublicationSearchClient.SpkPrinciple;
        var official = MarketPublicationQuery.Parse(spkSource, "i-SPK 128.31.a")!;
        if (official.PrincipleLookup != "128.31.a" || MarketPublicationQuery.Parse(spkSource, "dosya:378")?.FileId != "378" ||
            MarketPublicationQuery.Parse(spkSource, "dosya:../../../378") is not null)
            throw new InvalidOperationException("The SPK file selector accepted a malformed identity.");
        var address = new Uri(MarketPublicationAddresses.SpkPrincipleFiles + "378");
        var board = Pdf("2026/55 sayili SPK Haftalik Bulteni", "Kurul Karar Organi'nin i-SPK 128.31.a",
            "(31/08/2026 tarihli ve 53/1590 s.k.) sayili Ilke Karari");
        var proof = MarketPublicationPdf.VerifySpk(official.Number, address, board, default);
        if (proof.Record.IsoDate != "2026-08-31" || proof.BoardNumber != "53/1590" ||
            proof.BulletinNumber != "2026/55" || proof.Sha256.Length != 64)
            throw new InvalidOperationException("The SPK proof omitted the decision, bulletin or digest.");
        Expect("identity-unverified", () => MarketPublicationPdf.VerifySpk("i-SPK.128.30", address, board, default));
        Expect("identity-unverified", () => MarketPublicationPdf.VerifySpk(official.Number, address, Bytes("<html>PDF</html>"), default));

        var officialIndex = """
            [
              {"contentSource":"Mevzuat","title":"Bir tebliğ"},
              {"contentSource":"IlkeKarari","contentID":378,"link":"IlkeKarari/Dosya/378",
               "title":"Kurul Karar Organı’nın i-SPK 128.31.A (31/08/2026 Tarihli ve 53/1590 S.K.) Sayılı İlke Kararı",
               "kurulKararTarih":"31.08.2026","kurulToplantiNo":"53/1590","bultenYili":2026,"bultenNo":55}
            ]
            """;
        var directoryProof = MarketPublicationSpkDirectory.Read(Bytes(officialIndex), official.Number!);
        if (directoryProof is not { File: "378" } || !directoryProof.Matches(proof) ||
            MarketPublicationSpkDirectory.Read(Bytes(officialIndex), "i-SPK.128.30") is not null)
            throw new InvalidOperationException("The official SPK title index did not bind to primary PDF identity.");
        Expect("identity-unverified", () => MarketPublicationSpkDirectory.Read(
            Bytes(officialIndex.Replace("IlkeKarari/Dosya/378", "https://example.invalid/378", StringComparison.Ordinal)), official.Number!));
        Expect("source-changed", () => MarketPublicationSpkDirectory.Read(
            Bytes(officialIndex.Replace("378,\"link\"", "999999999999,\"link\"", StringComparison.Ordinal)), official.Number!));
        Console.WriteLine("Market publications OK · publisher scope and attachment · TSPB document date and type · SPK decision and bulletin identity");
    }

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static byte[] Pdf(params string[] lines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        for (var index = 0; index < lines.Length; index++)
            page.AddText(lines[index], 12, new PdfPoint(30, 700 - index * 16), font);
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
