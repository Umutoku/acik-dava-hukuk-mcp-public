using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class SayistayAuditChecks
{
    private const string Slug = "A123456789-sentetik-idare";
    private const string Category = SayistayAuditSearchClient.CentralPath;
    private const string PdfPath = "/reports/download/" + Slug;

    internal static void Run()
    {
        var listing = SayistayAuditPortal.ParseList(Html($"""
            <form method="get" action="{Category}">
              <input name="searchText"><select name="yil"></select>
            </form>
            <ul>
              <li><a href="/reports/{Slug}">Sentetik    Idare 2024</a></li>
              <li><a href="https://example.invalid/reports/A123456780-other-idare">Another Idare 2024</a></li>
              <li><a href="{Category}?searchText=idare&amp;yil=2024&amp;page=2">2</a></li>
            </ul>
            """), Category, 2024, 1);
        var report = listing.Rows.Single();
        if (!listing.HasMore || report.Institution != "Sentetik Idare")
            throw new Exception("Expected one official audit report and a further page.");

        var offsite = $"""<a href="https://example.invalid{PdfPath}">Indir</a>""";
        var official = $"""<a href="{PdfPath}">Indir</a>""";
        ExpectChange(() => SayistayAuditPortal.FindPdf(Html(offsite), report));
        var download = SayistayAuditPortal.FindPdf(Html(offsite + official), report);
        if (download.AbsolutePath != PdfPath || download.Host != report.Page.Host)
            throw new Exception("Expected only the linked official report PDF.");

        var pdf = BuildPdf();
        var result = SayistayAuditPdf.Read(pdf, report, 2024, CancellationToken.None);
        if (result.Partial || result.Sha256.Length != 64 || result.OpinionPage != 3 ||
            result.Finding is not ("BULGU 1: Test basligi", 4))
            throw new Exception("Expected the physical body pages, excluding the table of contents.");
        var incomplete = SayistayAuditPdf.Read(BuildPdf(includeFinding: false), report, 2024, CancellationToken.None);
        if (!incomplete.Partial || incomplete.Sha256.Length != 64 || incomplete.OpinionPage != 3 ||
            incomplete.Finding is not null)
            throw new Exception("A report with only an opinion must retain its verified evidence as partial.");
        ExpectChange(() => SayistayAuditPdf.Read(pdf, report, 2025, CancellationToken.None));
        ExpectChange(() => SayistayAuditPdf.Read("%PDF-broken"u8.ToArray(), report, 2024, CancellationToken.None));
        Console.WriteLine("Sayistay audit OK · official links only · cover identity and report year · physical opinion/finding pages · invalid PDF");
    }

    private static byte[] BuildPdf(bool includeFinding = true)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        string[][] pages =
        [
            ["SENTETIK IDARE", "2024 YILI", "SAYISTAY DENETIM RAPORU", "Eylul 2025"],
            ["ICINDEKILER", "6. DENETIM GORUSU", "BULGU 1: Test basligi"],
            ["6. DENETIM GORUSU", "Test gorus metni."],
            [includeFinding ? "BULGU 1: Test basligi" : "Bolum basligi", "Test bulgu metni."]
        ];
        foreach (var lines in pages)
        {
            var page = builder.AddPage(PageSize.A4);
            for (var index = 0; index < lines.Length; index++)
                page.AddText(lines[index], 12, new PdfPoint(30, 700 - 18 * index), font);
        }
        return builder.Build();
    }

    private static byte[] Html(string value) => Encoding.UTF8.GetBytes(value);

    private static void ExpectChange(Action evaluate)
    {
        try
        {
            evaluate();
            throw new Exception("Unexpected audit source response accepted.");
        }
        catch (ResearchFailure failure) when (failure.Code == "source-changed")
        {
        }
    }
}
