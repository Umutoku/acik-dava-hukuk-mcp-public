using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class InstitutionBulletinChecks
{
    internal static void Run()
    {
        var spk = new SearchRequest(BulletinSources.Spk, "2026/42", 1, new(BulletinText: "KAMU DUYURUSU"));
        const string spkLink = """
            <a href="/data/spk42.pdf"><span class="liste-baslik">Bülten No : 2026/42</span>
            <span class="liste-icerik">7 Aralık 2026</span></a>
            """;
        var issue = Select(spk, spkLink + spkLink);
        Assert(issue is { Date: "2026-12-07" } && issue.Address.AbsolutePath == "/data/spk42.pdf");
        Assert(Select(spk, spkLink.Replace("/data/spk42.pdf", "https://example.invalid/data/spk42.pdf", StringComparison.Ordinal)) is null);
        Expect("source-changed", () => Select(spk, spkLink + spkLink.Replace("spk42", "spk42-copy", StringComparison.Ordinal)));
        const string continuation = """<a href="?s=2">2</a>""";
        Assert(Index(spk, continuation) is { Issue: null, HasMore: true });
        Assert(Index(spk, continuation + spkLink) is { Issue: not null, HasMore: false });
        Assert(Index(spk, """<a href="https://example.invalid/spk-bultenleri/2026-yili-spk-bultenleri?s=2">2</a>""")
            is { Issue: null, HasMore: false });
        Assert(Index(spk, """<a href="?s=3">3</a>""") is { Issue: null, HasMore: false });

        var advertising = new SearchRequest(BulletinSources.Advertising, "364", 1, new());
        const string advertisingLink = """
            <div class="__content"><p>7 Aralık 2026 tarihli 364 sayılı Reklam Kurulu
            <a href="https://ticaret.gov.tr/data/364.pdf">Belge</a></p></div>
            """;
        Assert(Select(advertising, advertisingLink) is { Date: "2026-12-07" });
        Expect("source-changed", () => Select(advertising, "<p>missing directory</p>"));

        var insurance = new SearchRequest(BulletinSources.Insurance, "16", 1, new(BulletinSeries: BulletinSources.Journal));
        Assert(Select(insurance, """<a href="/content/CmsFiles/karardrgs16.pdf">PDF</a>""") is { Date: null });
        Assert(Select(insurance, """<a href="/content/CmsFiles/karardrgs16.pdf">Hakem Karar Dergisi 17</a>""") is null);

        var pdf = new PdfDocumentBuilder();
        var page = pdf.AddPage(PageSize.A4);
        page.AddText("KAMU DUYURUSU", 12, new PdfPoint(30, 700), pdf.AddStandard14Font(Standard14Font.Helvetica));
        var bytes = pdf.Build();
        var published = Read(bytes, issue!, spk);
        Assert(published.Documents.Single() is { State: "bulletin-match" } row &&
            row.Details?["matchPages"] == "1" && row.Details?["scannedPages"] == "1");
        Assert(Read(bytes, issue!, spk with { Filters = new(BulletinText: "eşleşmeyen metin") }).Documents.Count == 0);
        Expect("source-changed", () => Read("malformed"u8.ToArray(), issue!, spk));
        Expect("unsupported-filter", () => BulletinQuery.Validate("kanun", "kanun no", 1, new(BulletinText: "passage")));
        Console.WriteLine("Institution bulletins OK · three index formats · foreign and ambiguous links · bounded PDF evidence");
    }

    private static BulletinIssue? Select(SearchRequest input, string markup) =>
        Index(input, markup).Issue;

    private static BulletinIndexPage Index(SearchRequest input, string markup) =>
        BulletinIndex.Read(Encoding.UTF8.GetBytes(markup), BulletinSources.Directory(input), input);

    private static SearchPage Read(byte[] bytes, BulletinIssue issue, SearchRequest input) =>
        BulletinPdfEvidence.Read(bytes, issue, BulletinSources.Directory(input), input, TimeProvider.System, CancellationToken.None);

    private static void Assert(bool matched)
    {
        if (!matched)
            throw new InvalidOperationException("Unexpected institution bulletin result.");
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
