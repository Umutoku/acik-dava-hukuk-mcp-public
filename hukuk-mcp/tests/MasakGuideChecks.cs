using System.Net;
using System.Text.Json;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class MasakGuideChecks
{
    private const string GuideQuery = "yetkili-muesseseler";
    private const string Date = "2025-09-12";

    internal static async Task Run()
    {
        var guide = MasakGuideCatalogue.Find(GuideQuery, new()).Single();
        if (MasakGuideCatalogue.Find("MSK-RHB-ŞİB-022-2", new(From: Date, To: Date)).Single() != guide ||
            MasakGuideCatalogue.Find(GuideQuery, new(To: "2025-09-11")).Length != 0)
            throw new Exception("MASAK sector, document number, or date filtering failed.");

        ExpectChange(() => MasakGuidePdf.Verify(Pdf(guide, "11.09.2025"), guide, CancellationToken.None));
        ExpectChange(() => MasakGuidePdf.Verify(Pdf(guide, "12.09.2025", "Ornek sektor"), guide, CancellationToken.None));
        ExpectChange(() => MasakGuidePdf.Verify("%PDF-broken"u8.ToArray(), guide, CancellationToken.None));

        var handler = new StubHandler(message =>
        {
            if (message.Method != HttpMethod.Get || message.RequestUri?.AbsoluteUri != guide.PdfUrl)
                throw new Exception("Unexpected MASAK PDF destination.");
            var content = new ByteArrayContent(Pdf(guide, "12.09.2025"));
            content.Headers.ContentType = new("application/pdf");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        using var http = new HttpClient(handler);
        var clock = new ManualClock();
        var state = Path.Combine(Path.GetTempPath(), "hukuk-mcp-masak-" + Guid.NewGuid().ToString("N"));
        var client = new MasakGuideSearchClient(new(http, new(state, clock), clock), clock);
        var approved = false;
        var request = new SearchRequest(MasakGuideSearchClient.Source, GuideQuery, 1, new(From: Date, To: Date));
        _ = await client.Search(request with { Page = 2 }, () => approved = true, CancellationToken.None);
        if (handler.Calls != 0 || approved)
            throw new Exception("MASAK empty page triggered a request.");
        var output = await client.Search(request, () => approved = true, CancellationToken.None);
        var row = output.Documents.Single();
        if (handler.Calls != 1 || !approved || row.Details?["documentNumber"] != guide.DocumentNumber ||
            row.Details["versionDate"] != Date || row.Details["versionLabel"] != "2.0" ||
            row.Details["pageCount"] != "3" || row.Sha256.Length != 64 || row.Text.Length != 0)
            throw new Exception("MASAK PDF evidence failed.");
        Console.WriteLine("MASAK guides OK · fixed official PDF · sector and version/date · hash and page count");
    }

    internal static async Task Live(string stateDirectory, string query)
    {
        using var http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(8)
        });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AcikDava-HukukMcp/0.1");
        var clock = TimeProvider.System;
        var state = Path.GetFullPath(stateDirectory);
        var client = new MasakGuideSearchClient(new(http, new(state, clock), clock, new(state)), clock);
        try
        {
            var request = new SearchRequest(MasakGuideSearchClient.Source, query, 1, new());
            var result = await client.Search(request, () => { }, CancellationToken.None);
            var row = result.Documents.Single();
            Console.WriteLine(JsonSerializer.Serialize(new { row.Id, row.Url, row.Sha256, row.Details }));
        }
        catch (ResearchFailure failure)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { failure.Code, failure.RetryAt }));
            Environment.ExitCode = 1;
        }
    }

    private static byte[] Pdf(MasakGuide guide, string date, string? sector = null)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        string[][] pages =
        [
            [sector ?? MasakGuidePdf.Compact(guide.Sector), "Supheli Islem Bildirim Rehberi",
                "Mali Suclari Arastirma Kurulu Baskanligi"],
            ["Surum Tablosu", "1.2 12.04.2019 Guncelleme", "2.0 " + date + " Guncelleme"],
            [MasakGuidePdf.Compact(guide.DocumentNumber)]
        ];
        foreach (var lines in pages)
        {
            var page = builder.AddPage(PageSize.A4);
            for (var index = 0; index < lines.Length; index++)
                page.AddText(lines[index], 12, new PdfPoint(30, 700 - 18 * index), font);
        }
        return builder.Build();
    }

    private static void ExpectChange(Action check)
    {
        try
        {
            check();
            throw new Exception("A changed MASAK document was accepted.");
        }
        catch (ResearchFailure failure) when (failure.Code == "source-changed") { }
    }
}
