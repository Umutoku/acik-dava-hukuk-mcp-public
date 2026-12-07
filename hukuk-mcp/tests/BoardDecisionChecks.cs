using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using static AcikDava.HukukMcp.BoardDecisionRoutes;

internal static class BoardDecisionChecks
{
    private const string ArchivePdf = "/Eklentiler/Dosyalar/01234567-89ab-cdef-0123-456789abcdef.pdf";
    private const string DecisionUrl = "/UstKurulKarar/Detay/1234";

    internal static void Run()
    {
        CheckAnonymizedArchive();
        CheckPublicEthics();
        CheckBroadcastRoutes();
        Console.WriteLine("Board decisions OK · anonymous HSK identity · public ethics series · RTÜK inclusive date and official detail");
    }

    private static void CheckAnonymizedArchive()
    {
        var html = $"""
            <div class="icsayfa"><div class="icmetinalan"><div class="icbaslik">Disiplin Kararları <span>30.09.2022</span></div>
            <div class="icicerik"><table><tr><td rowspan="2">UYARMA (MADDE 63)</td>
            <td><a href="{ArchivePdf}"><img alt=""></a></td></tr>
            <tr><td><a href="{ArchivePdf}">A-1</a></td></tr></table></div></div></div>
            """;
        var entry = BoardJudicialDecisionIndex.Read(Bytes(html), Index(HskDiscipline, 1), HskDiscipline).Entries.Single();
        if (entry.Key != "63-A-1" || entry.ArchiveLabel != "A-1" || entry.Number != "" || entry.Date != "" ||
            BoardDecisionQuery.Parse(Hsk, "disiplin: 63 A-1") is not { Exact: true } selector || !selector.Matches(entry))
            throw new Exception("HSK archive metadata promoted a masked value or dropped the category.");
        ExpectFailure("source-changed", () => BoardJudicialDecisionIndex.Read(Bytes(html.Replace(ArchivePdf,
            "https://example.invalid" + ArchivePdf, StringComparison.Ordinal)), Index(HskDiscipline, 1), HskDiscipline));
        ExpectFailure("unsupported-filter", () => BoardDecisionSearchClient.Validate(Hsk, "disiplin: 63 A-1", 1,
            new SearchFilters(From: "2022-09-30")));

        var verified = BoardDecisionEvidence.Read(HskDiscipline, entry,
            CreatePdf("1 HAKIMLER VE SAVCILAR KURULU", "IKINCI DAIRE KARARI", "Karar No: .....", "Karar Tarihi: ....."),
            CancellationToken.None);
        if (verified is not { Number: "", Date: "", Limitation: BoardDecisionEvidence.Redacted, DocumentVerified: true })
            throw new Exception("The HSK PDF must preserve the publisher's redaction.");
        ExpectFailure("identity-unverified", () => BoardDecisionEvidence.Read(HskDiscipline, entry,
            CreatePdf("HAKIMLER VE SAVCILAR KURULU", "IKINCI DAIRE KARARI", "Karar No: 2022/12"), CancellationToken.None));
    }

    private static void CheckPublicEthics()
    {
        const string pdf = "/media/abcd1234/kurul.pdf";
        var violation = $"""
            <main id="content"><h1>Etik İhlal Kararları</h1><div class="card-container">
            <div class="_df_thumb" data-title="2022/18"><a href="{pdf}">Belge</a></div>
            <div class="document-content"><p>Sentetik kamu ihlal kararı.</p></div>
            <div class="documentKeywords-content"><p>Tarafsızlık</p></div></div></main>
            """;
        var example = BoardPublicEthicsIndex.Read(Bytes(violation), Index(EthicsViolation, 1), EthicsViolation).Entries.Single();
        if (example.Number != "2022/18" || example.Date != "" || example.Keywords != "Tarafsızlık" ||
            BoardDecisionQuery.Parse(Ethics, "ihlal: tarafsızlık") is not { } term || !term.Matches(example))
            throw new Exception("The ethics violation document was not grounded in its published row.");

        var principle = $"""
            <main id="content"><h1>İlke Kararları</h1><div class="entry themeform"><ul>
            <li><a href="{pdf}">2024/108 sayılı İlke Kararı</a> (Sentetik ilke)</li><li>Bağlantısı olmayan metin</li>
            </ul></div></main><div class="sidebar"><a href="/icerikler/ilke/">10.09.2024 Tarihli ve 2024/108 Sayılı İlke Kararı</a></div>
            """;
        var series = BoardPublicEthicsIndex.Read(Bytes(principle), Index(EthicsPrinciple, 1), EthicsPrinciple);
        if (!series.Incomplete || series.Entries.Single() is not { Number: "2024/108", Date: "2024-09-10" })
            throw new Exception("The principle decision must retain directory evidence and missing attachments.");

        var proof = BoardDecisionEvidence.Read(EthicsViolation, example,
            CreatePdf("KAMU GOREVLILERI ETIK KURULU", "Karar Tarihi: .../.../2022", "Karar Numarasi: 2022/18"), CancellationToken.None);
        var scan = BoardDecisionEvidence.Read(EthicsPrinciple, series.Entries.Single(), CreatePdf(), CancellationToken.None);
        if (proof is not { Date: "", Number: "2022/18", Year: "2022", Limitation: BoardDecisionEvidence.RedactedDate } ||
            scan is not { DocumentVerified: false, Limitation: BoardDecisionEvidence.NoText })
            throw new Exception("Ethics PDF verification must distinguish redacted dates and scans.");
    }

    private static void CheckBroadcastRoutes()
    {
        var html = $"""
            <article id="content"><div class="kararlar-article-asagi-kismi"><div class="row"><div>
            <div class="kararlar-header-p-kirmizi"><div><b>Toplantı No:</b> 2026/42</div>
            <div><b>Toplantı Tarihi:</b> 5.11.2026</div><div><b>Karar No:</b> 4</div></div></div>
            <p class="kararlar-p-sade"><a href="{DecisionUrl}">Sentetik yayın kararı</a></p></div></div></article>
            """;
        var index = Index(RtukDecision, 1);
        var row = BoardBroadcastDecisionIndex.Read(Bytes(html), index, RtukDecision).Entries.Single();
        var filter = new SearchFilters(From: "2026-11-05", To: "2026-11-05");
        var selector = BoardDecisionQuery.Parse(Rtuk, "2026/42/4") ?? throw new Exception("Missing RTÜK key parser.");
        using var form = selector.Request(index, filter);
        var wire = form.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        if (row.Key != "2026/42/4" || !selector.Matches(row) || !BoardDecisionQuery.MatchesDate(row.Date, filter) ||
            BoardDecisionQuery.MatchesDate("2026-11-06", filter) || form.Method != HttpMethod.Post ||
            !wire.Contains("ToplantiBaslangic=2026-11-04", StringComparison.Ordinal) ||
            !wire.Contains("ToplantiBitis=2026-11-06", StringComparison.Ordinal))
            throw new Exception("RTÜK published identifiers or inclusive HTTP date bounds changed.");

        const string detail = """
            <article><section class="upcoming-events-block"><div>
            <div><strong>Toplantı No:</strong> <label>2026/42</label></div>
            <div><strong>Toplantı Tarihi:</strong> <label>5.11.2026</label></div>
            <div><strong>Karar No:</strong> <label>4</label></div>
            <div id="content"><p>Sentetik karar metni.</p><script>hiddenScript()</script></div></div></section></article>
            """;
        var result = BoardDecisionEvidence.Read(RtukDecision, row, Bytes(detail), CancellationToken.None);
        if (!result.DocumentVerified || result.Excerpt != "Sentetik karar metni." || result.Sha256.Length != 64)
            throw new Exception("RTÜK document evidence did not preserve the verified publication text.");
        ExpectFailure("identity-unverified", () => BoardDecisionEvidence.Read(RtukDecision,
            row with { Number = "3" }, Bytes(detail), CancellationToken.None));
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] CreatePdf(params string[] lines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        for (var index = 0; index < lines.Length; index++)
            page.AddText(lines[index], 12, new PdfPoint(30, 700 - index * 20), font);
        return builder.Build();
    }

    private static void ExpectFailure(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new Exception($"Expected a source-scoped {code} failure.");
    }
}
