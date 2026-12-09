using System.Net;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class ProcurementChecks
{
    internal static async Task Run(string directory, ManualClock clock)
    {
        var handler = new StubHandler(message =>
        {
            if (message.Method != HttpMethod.Post || !message.Headers.Contains(ProcurementSources.VersionHeader))
                throw new Exception("Wrong procurement protocol.");
            using var body = JsonDocument.Parse(message.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            string response;
            if (message.RequestUri?.AbsoluteUri == ProcurementSources.BoardService)
            {
                var criterion = body.RootElement.GetProperty("sorgulaKurulKararlari").GetProperty("keyValuePairs")
                    .GetProperty("keyValueOfstringanyType")[0];
                if (criterion.GetProperty("value").GetString() != "2026/UM.IV-2866")
                    throw new Exception("Wrong board identifier.");
                response = """
                    {"SorgulaKurulKararlariResponse":{"SorgulaKurulKararlariResult":{"KurulKararTutanakDetayListesi":[
                    {"KurulKararTutanakDetayi":[{"KararNo":"2026/UM.IV-2866","KararTarihi":"2026-11-18T00:00:00",
                    "IKN":"2026/1621650","IdareAdi":"Örnek kamu idaresi"}]}]}}}
                    """;
            }
            else if (message.RequestUri?.AbsoluteUri == ProcurementSources.TenderService)
            {
                if (body.RootElement.GetProperty("iknSayi").GetInt32() != 1621650)
                    throw new Exception("Wrong public tender identifier.");
                clock.Now += RequestBudget.IntervalFor(ProcurementSources.PortalHost);
                response = """{"totalCount":1,"list":[{"id":42,"ikn":"2026/1621650","ihaleAdi":"Örnek ihale"}]}""";
            }
            else if (message.RequestUri?.AbsoluteUri == ProcurementSources.NoticeService)
            {
                if (body.RootElement.GetProperty("ihaleId").GetInt64() != 42)
                    throw new Exception("Unverified tender ID was reused.");
                response = """
                    {"list":[{"id":7,"ilanTip":"1","ilanTarihi":"2026-11-18","ilanTipAciklama":"İhale İlanı"},
                             {"id":8,"ilanTip":"4","ilanTarihi":"2026-11-20","ilanTipAciklama":"Sonuç İlanı"}]}
                    """;
            }
            else
                throw new Exception("Unexpected procurement endpoint.");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response, Encoding.UTF8, ProcurementSources.Json) };
        });
        using var http = new HttpClient(handler);
        var client = new OfficialSearchClient(new OfficialTransport(http, new RequestBudget(directory, clock), clock), clock);
        var board = await client.Search(new(ProcurementSources.Decisions, "2026/UM.IV-2866", 1, new()), () => { }, CancellationToken.None);
        if (board.Documents.Single() is not { KararNo: "2026/UM.IV-2866", NextAction: { } tenderAction } ||
            SearchRequest.Parse(tenderAction.Arguments) is not { Source: ProcurementSources.Tenders, Query: "edevlet: 2026/1621650" })
            throw new Exception("Board citation was not parsed.");
        clock.Now += RequestBudget.IntervalFor(ProcurementSources.PortalHost);
        var notice = await client.Search(new(ProcurementSources.Tenders, "2026/1621650", 1, new()), () => { }, CancellationToken.None);
        if (notice.Documents.Single().Details?["noticeId"] != "7" || handler.Calls != 3)
            throw new Exception("Initial notice must be kept separate from outcome.");
        var bulletinReader = new BulletinArchiveReader(clock);
        CheckPartialBulletin(bulletinReader);
        CheckNoticeTypes(bulletinReader);
        Console.WriteLine("Procurement OK · public board envelope · exact registration · initial notice separated");
    }

    private static void CheckPartialBulletin(BulletinArchiveReader reader)
    {
        const string date = "2026-09-17";
        const string ikn = "2026/1621650";
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            Pdf(zip, "BULTEN_17092026_MAL_SONUC.pdf", 451, "Unrelated outcome.");
            Pdf(zip, "BULTEN_17092026_MAL.pdf", 2, ikn);
        }
        var request = new SearchRequest(ProcurementSources.Bulletin, date, 1, new(ProcurementType: "mal", Ikn: ikn));
        try
        {
            reader.Read("<html>Unexpected archive replacement.</html>"u8.ToArray(), request, new(2026, 9, 17),
                BulletinType.Read("mal")!, CancellationToken.None);
            throw new Exception("An invalid upstream archive was accepted.");
        }
        catch (ResearchFailure error) when (error.Code == "source-changed") { }

        var result = reader.Read(bytes.ToArray(), request, new(2026, 9, 17), BulletinType.Read("mal")!, CancellationToken.None);
        var notice = result.Documents.Single();
        if (result.TotalKnown || result.SearchScope != BulletinArchiveReader.PartialScope ||
            notice.Details?["noticeType"] != BulletinNoticeClassifier.Unverified ||
            notice.Details?["bulletinSection"] != "ilan" || notice.Details["matchPage"] != "2" || notice.EsasNo != ikn ||
            notice.NextAction is not { Tool: LocalSearchRequest.Tool } action ||
            LocalSearchRequest.Parse(action.Arguments) is not { Mode: LocalSearchRequest.Exact, Sha256: { } digest, Page: 2 } ||
            digest != notice.Sha256)
            throw new Exception("A capped outcome document hid the verified notice.");

        try
        {
            reader.Read(bytes.ToArray(), request with { Filters = request.Filters with { Ikn = "2026/1234567" } },
                new(2026, 9, 17), BulletinType.Read("mal")!, CancellationToken.None);
            throw new Exception("A capped scan was presented as a complete no-match result.");
        }
        catch (ResearchFailure error) when (error.Code == "needs-review") { }
    }

    private static void CheckNoticeTypes(BulletinArchiveReader reader)
    {
        const string ikn = "2026/1621650";
        const string label = "Ihale Kayit Numarasi (IKN) : " + ikn;
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            Pdf(zip, "BULTEN_17092026_MAL.pdf", 1, "28. " + ikn + " ICINDEKILER .................... 1",
                "1. IHALE ON ILANLARI", label, "2. IHALE ILANLARI", label,
                "3. IHALE DUZELTME ILANLARI", "DUZELTME ILANI", label,
                "4. IHALE IPTAL ILANLARI", "IHALE IPTAL ILANI", label,
                "5. KAPSAM DISI SATIS IHALELERININ ILANI", "Ihale Kayit Numarasi (IKN) : 2026/777");
            Pdf(zip, "BULTEN_17092026_MAL_SONUC.pdf", 1, "SONUC ILANI", label);
        }
        var request = new SearchRequest(ProcurementSources.Bulletin, "2026-09-17", 1, new(ProcurementType: "mal", Ikn: ikn));
        var result = reader.Read(bytes.ToArray(), request, new(2026, 9, 17), BulletinType.Read("mal")!, CancellationToken.None);
        string[] expected = [BulletinNoticeClassifier.Preliminary, BulletinNoticeClassifier.Initial, BulletinNoticeClassifier.Correction,
            BulletinNoticeClassifier.Cancellation, BulletinNoticeClassifier.Outcome];
        if (!result.TotalKnown || result.HasMore != false || result.Documents.Select(document => document.Id).Distinct().Count() != 5 ||
            result.Documents.Select(document => document.Title).Distinct().Count() != 5 ||
            !result.Documents.Select(document => document.Details!["noticeType"]).SequenceEqual(expected))
            throw new Exception("The five notice types must remain distinct even with the same registration and PDF.");
        var unknown = reader.Read(bytes.ToArray(), request with { Filters = request.Filters with { Ikn = "2026/777" } },
            new(2026, 9, 17), BulletinType.Read("mal")!, CancellationToken.None);
        if (unknown.Documents.Single().Details?["noticeType"] != BulletinNoticeClassifier.Unverified)
            throw new Exception("An unrecognized bulletin section inherited a preceding notice type.");
    }

    private static void Pdf(ZipArchive archive, string name, int pages, params string[] lastPageLines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        for (var index = 0; index < pages; index++)
        {
            var page = builder.AddPage(PageSize.A4);
            if (index == pages - 1)
            {
                for (var line = 0; line < lastPageLines.Length; line++)
                    page.AddText(lastPageLines[line], 12, new PdfPoint(30, 700 - 18 * line), font);
            }
        }
        using var entry = archive.CreateEntry(name).Open();
        entry.Write(builder.Build());
    }
}
