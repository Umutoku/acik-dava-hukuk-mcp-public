using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class RightsDecisionChecks
{
    private const string KdkTable = """
        {"recordsFiltered":1,"data":[{"sikayeT_NO":"2017/2171","karaR_NO":"4153",
          "karaR_TARIH":"2017-04-28T00:00:00","karaR_YAYIN_URL":"20170317\\41121\\Yayin\\Karar-2017-2171.pdf",
          "karaR_TURU":"Tavsiye Kararı","evraK_KONU":"Yükseköğretim sınavına geç kalma"}]}
        """;
    private const string TihekTable = """
        {"recordsFiltered":"1","data":[{"baslik":"2025/124 Sayılı Kurul Kararı",
          "konu":"İncelenemezlik","karar":"e8sgoe.pdf","aciklama":"Portal özeti"}]}
        """;
    private const string TbbTable = """
        <section class="discipline-page"><span id="dkCount">1 karar</span>
        <table class="od-tbl"><tbody><tr>
          <td class="dk-tek">
            <div><b>Tarih:</b><time datetime="2026-09-12">12 Eylül 2026</time></div>
            <div><b>Esas No:</b> 2026/769</div><div><b>Karar No:</b> 2026/832</div>
          </td>
          <td class="dk-konu"><span>Tebligat usulü</span><a class="dk-btn" href="/disiplin-kararlari/2123">Kararı Görüntüle</a></td>
        </tr></tbody></table></section>
        """;
    private const string TbbDocument = """
        <article class="dk-doc"><h2 id="dkDocBaslik">Türkiye Barolar Birliği Disiplin Kurulu Kararı</h2>
          <div class="dk-doc-meta">
            <span><b>Tarih:</b><time datetime="2026-09-12">12 Eylül 2026</time></span>
            <span><b>Esas No:</b> 2026/769</span><span><b>Karar No:</b> 2026/832</span>
          </div>
          <div class="dk-doc-metin"><p>Tebligat resmî karar metni.</p><script>removedContent()</script></div>
        </article><footer>Kurumsal altbilgi</footer>
        """;

    internal static async Task Run()
    {
        var kdk = RightsDecisionSearchClient.Kdk;
        var tihek = RightsDecisionSearchClient.Tihek;
        var tbb = RightsDecisionSearchClient.Tbb;
        var kdkInput = new SearchRequest(kdk, "2017/2171", 1, new(From: "2017-04-28", To: "2017-04-28"));
        using var kdkRequest = RightsDecisionTables.Request(kdkInput, true);
        var raw = await kdkRequest.Content!.ReadAsStringAsync();
        Require(kdkRequest.Method == HttpMethod.Post && kdkRequest.RequestUri?.AbsolutePath == RightsDecisionTables.KdkPostPath &&
            raw.Contains("basnoyil=2017&basnosayi=2171&karbas=28%2F04%2F2017&karbit=28%2F04%2F2017", StringComparison.Ordinal),
            "KDK public form application identifier and dates");

        var kdkRow = RightsDecisionTables.Read(kdk, Bytes(KdkTable)).Items.Single();
        Require(kdkRow.DecisionNumber == "4153" && kdkRow.LookupNumber == "2017/2171" && kdkRow.DecisionType == "Tavsiye Kararı" &&
            kdkRow.Document?.AbsolutePath == RightsDecisionTables.KdkDownloadPath, "KDK separate application and decision identities");
        var kdkHeader = """
            TÜRKİYE BÜYÜK MİLLET MECLİSİ
            KAMU DENETÇİLİĞİ KURUMU
            SAYI : 86171061-101.07.04-
            BAŞVURU NO : 2017/2171
            KARAR TARİHİ :
            TAVSİYE KARARI
            E.4153
            28/04/2017
            """;
        Require(RightsDecisionDocument.VerifyPdfHeader(kdk, kdkRow, kdkHeader) == kdkRow.Date, "KDK detached PDF header fields");
        Changed(() => RightsDecisionDocument.VerifyPdfHeader(kdk, kdkRow with { DecisionNumber = "4154" }, kdkHeader));
        var wrongKdkPath = KdkTable.Replace("Karar-2017-2171.pdf", "..Karar-2017-2171.pdf", StringComparison.Ordinal);
        Require(RightsDecisionTables.Read(kdk, Bytes(wrongKdkPath)) is { Incomplete: true, Items: [{ Document: null }] },
            "KDK unknown download shape retains directory evidence only");

        var tihekInput = new SearchRequest(tihek, "2025/124", 1, new());
        using var tihekRequest = RightsDecisionTables.Request(tihekInput, true);
        raw = await tihekRequest.Content!.ReadAsStringAsync();
        Require(tihekRequest.RequestUri?.Query == "?lang=0" && raw.Contains("kelime=2025%2F124&yil1=2025&yil2=2025", StringComparison.Ordinal),
            "TİHEK public form identity and year");
        var tihekRow = RightsDecisionTables.Read(tihek, Bytes(TihekTable)).Items.Single();
        Require(tihekRow.Date is null && tihekRow.DecisionType == "İncelenemezlik" &&
            tihekRow.Document is { } pdf && RightsDecisionTables.IsTihekPdfPath(pdf.AbsolutePath),
            "TİHEK native classification and PDF without invented date");
        var tihekHeader = """
            TÜRKİYE İNSAN HAKLARI VE EŞİTLİK KURUMU
            Başvuru Numarası : 2024/2293
            Toplantı Tarihi/Sayısı : 12.03.2025/51
            Karar Numarası : 2025/124
            """;
        Require(RightsDecisionDocument.VerifyPdfHeader(tihek, tihekRow, tihekHeader) == new DateOnly(2025, 3, 12),
            "TİHEK decision number and meeting date");
        Changed(() => RightsDecisionDocument.VerifyPdfHeader(tihek, tihekRow, tihekHeader.Replace("2025/124", "2025/125", StringComparison.Ordinal)));
        Changed(() => RightsDecisionDocument.VerifyPdfHeader(tihek, tihekRow, tihekHeader + "\nKarar Numarası : 2025/125"));
        Changed(() => RightsDecisionDocument.VerifyPdfHeader(tihek, tihekRow, tihekHeader + "\nToplantı Tarihi : 13.03.2025"));
        Changed(() => RightsDecisionDocument.VerifyPdfHeader(tihek, tihekRow,
            tihekHeader.Replace("TÜRKİYE İNSAN HAKLARI VE EŞİTLİK KURUMU", "Başka kurum", StringComparison.Ordinal) +
            "\nI. OLAYLAR\nTÜRKİYE İNSAN HAKLARI VE EŞİTLİK KURUMU"));
        Require(RightsDecisionDocument.VerifyPdfHeader(tihek, tihekRow,
            tihekHeader + "\nToplantı Tarihi : 12/03/2025\nI. OLAYLAR\nKarar Numarası : 2024/215") ==
            new DateOnly(2025, 3, 12), "TİHEK equivalent dates and body citations");
        Changed(() => RightsDecisionTables.Read(tihek, Bytes(TihekTable.Replace("e8sgoe.pdf", "../e8sgoe.pdf", StringComparison.Ordinal))));
        Require(RightsDecisionDocument.RequiresVerification(Bytes("<html><form id=\"challenge-form\"></form></html>")) &&
            !RightsDecisionDocument.RequiresVerification(Bytes(TihekTable)), "Explicit HTML verification challenge");
        await CheckTihekDirectPdf();

        using var tbbRequest = RightsBarDecisions.Request(new SearchRequest(tbb, "2026/832", 1, new()), true);
        Require(tbbRequest.RequestUri?.Query == "?arama=2026%2F832&yil=2026&page=1",
            "TBB publisher number and year filter");
        var tbbRow = RightsBarDecisions.Read(Bytes(TbbTable), tbbRequest.RequestUri!).Items.Single();
        var proof = RightsDecisionDocument.Verify(tbb, tbbRow, Bytes(TbbDocument), CancellationToken.None);
        Require(tbbRow.BasisNumber == "2026/769" && tbbRow.DecisionNumber == "2026/832" &&
            proof is { Date.Year: 2026, Hash.Length: 64 } && proof.Excerpt == "Tebligat resmî karar metni.",
            "TBB official HTML identity, body boundaries and hash");
        Changed(() => RightsDecisionDocument.Verify(tbb, tbbRow, Bytes(TbbDocument.Replace("2026/832", "2026/833", StringComparison.Ordinal)),
            CancellationToken.None));
        Changed(() => RightsBarDecisions.Read(Bytes(TbbTable.Replace("/disiplin-kararlari/2123",
            "https://example.invalid/disiplin-kararlari/2123", StringComparison.Ordinal)), tbbRequest.RequestUri!));
        await CheckDirectoryDateFilter();
        Console.WriteLine("Rights decisions OK · official forms and identities · PDFs and HTML · date filters · malformed and out-of-source records");
    }

    private static async Task CheckDirectoryDateFilter()
    {
        var root = Directory.CreateTempSubdirectory("hukuk-rights-directory-date-");
        try
        {
            var clock = new ManualClock { Now = DateTimeOffset.UtcNow };
            var requests = 0;
            using var http = new HttpClient(new StubHandler(request =>
            {
                Require(++requests == 1 && request.RequestUri?.AbsolutePath == "/disiplin-kararlari",
                    "An out-of-range directory row must not trigger a decision download");
                return new(HttpStatusCode.OK)
                {
                    Content = new StringContent(TbbTable, Encoding.UTF8, RightsDecisionSearchClient.Html)
                };
            }));
            var client = new RightsDecisionSearchClient(new OfficialTransport(http, new(root.FullName, clock), clock), clock);
            var input = new SearchRequest(RightsDecisionSearchClient.Tbb, "2026/832", 1, new(To: "2026-09-11"));
            var outsideRange = await client.Search(input, () => { }, CancellationToken.None);
            Require(requests == 1 && outsideRange is { Total: 0, TotalKnown: true, Documents.Count: 0 },
                "The closest out-of-range TBB row must be excluded from search results");
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static async Task CheckTihekDirectPdf()
    {
        const string decision = "2025/124";
        const string file = "e8sgoe.pdf";
        const string date = "2025-03-12";
        var tihek = RightsDecisionSearchClient.Tihek;
        var input = new SearchRequest(tihek, $"pdf:{decision} | {file}", 1, new(From: date, To: date));
        RightsDecisionSearchClient.Validate(tihek, input.Query, input.Page, input.Filters);
        RightsDecisionSearchClient.Validate(tihek, "işçi | işveren", 1, new());
        InvalidQuery(() => RightsDecisionSearchClient.Validate(tihek, $"pdf:{decision} | https://example.invalid/{file}", 1, new()));
        InvalidQuery(() => RightsDecisionSearchClient.Validate(tihek, $"pdf:{decision} | ../{file}", 1, new()));
        InvalidQuery(() => RightsDecisionSearchClient.Validate(tihek, input.Query, 2, new()));

        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        page.AddText("TURKIYE INSAN HAKLARI VE ESITLIK KURUMU", 12, new PdfPoint(30, 750), font);
        page.AddText("Toplanti Tarihi/Sayisi : 12.03.2025/51", 12, new PdfPoint(30, 726), font);
        page.AddText($"Karar Numarasi : {decision}", 12, new PdfPoint(30, 702), font);
        page.AddText("I. OLAYLAR", 12, new PdfPoint(30, 678), font);
        page.AddText("Sentetik basvuru sahibi: ozel@example.invalid", 12, new PdfPoint(30, 654), font);
        var bytes = builder.Build();
        CheckTihekLocalPreview(bytes, decision, file, date);
        await CheckTihekDirectoryAndPdf(bytes, decision, file, date);
        var requests = 0;
        using var http = new HttpClient(new StubHandler(request =>
        {
            requests++;
            Require(request.Method == HttpMethod.Get &&
                request.RequestUri == RightsDecisionTables.TihekPublishedPdf(file), "TİHEK fixed PDF destination");
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue(RightsDecisionSearchClient.Pdf);
            return response;
        }));
        var root = Path.Combine(Path.GetTempPath(), "hukuk-tihek-" + Guid.NewGuid().ToString("N"));
        var clock = new ManualClock { Now = DateTimeOffset.UtcNow };
        var budget = new RequestBudget(root, clock);
        var client = new RightsDecisionSearchClient(new OfficialTransport(http, budget, clock), clock);
        var approvals = 0;
        try
        {
            var result = await client.Search(input, () => approvals++, CancellationToken.None);
            var item = result.Documents.Single();
            Require(approvals == 1 && item.KararNo == decision && item.DecisionDate == date &&
                item.Sha256.Length == 64 && item.Details?["proof"] == "official-document-verified" &&
                !item.Details.ContainsKey("decisionType"), "TİHEK direct PDF identity and no invented directory classification");
            clock.Now += RequestBudget.MinimumInterval;
            try
            {
                await client.Search(input with { Query = $"pdf:2025/125 | {file}" }, () => approvals++, CancellationToken.None);
                throw new InvalidOperationException("TİHEK accepted a different decision number.");
            }
            catch (ResearchFailure error) when (error.Code == "source-changed") { }
            clock.Now += RequestBudget.MinimumInterval;
            var outsideDate = await client.Search(input with { Filters = new(From: "2025-03-13") },
                () => approvals++, CancellationToken.None);
            Require(outsideDate.Documents.Count == 0, "TİHEK direct PDF verified date filter");

            clock.Now += RequestBudget.MinimumInterval;
            DateTimeOffset reviewUntil;
            using (var permit = budget.Acquire(OfficialBudgetHosts.Tihek))
                reviewUntil = permit.PauseForReview();
            foreach (var withheld in new[] { input, input with { Query = decision } })
            {
                try
                {
                    await client.Search(withheld, () => approvals++, CancellationToken.None);
                    throw new InvalidOperationException("TİHEK request ignored the retained source cooldown.");
                }
                catch (ResearchFailure error) when (error.Code == "rate-limited" && error.RetryAt == reviewUntil) { }
            }
            Require(requests == 3 && approvals == 3, "TİHEK PDF and directory share the same cooldown without sending");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static async Task CheckTihekDirectoryAndPdf(byte[] pdf, string decision, string file, string date)
    {
        var root = Directory.CreateTempSubdirectory("hukuk-tihek-directory-");
        var clock = new ManualClock { Now = DateTimeOffset.UtcNow };
        var sent = new List<HttpMethod>();
        var showChallenge = false;
        using var http = new HttpClient(new StubHandler(request =>
        {
            sent.Add(request.Method);
            if (request.Method == HttpMethod.Post)
            {
                Require(request.RequestUri?.AbsolutePath == RightsDecisionTables.TihekPostPath &&
                    request.RequestUri.Query == "?lang=0", "TİHEK directory fixed POST route");
                clock.Now += RequestBudget.MinimumInterval;
                // Some public form responses carry JSON in a text/html envelope.
                return Reply(showChallenge ? Bytes("<html><form id=\"challenge-form\"></form></html>") : Bytes(TihekTable),
                    RightsDecisionSearchClient.Html);
            }
            Require(request.Method == HttpMethod.Get && request.RequestUri == RightsDecisionTables.TihekPublishedPdf(file),
                "The exact TİHEK row supplies the PDF address");
            return Reply(pdf, RightsDecisionSearchClient.Pdf);
        }));
        var tihek = RightsDecisionSearchClient.Tihek;
        var client = new RightsDecisionSearchClient(new OfficialTransport(http, new(root.FullName, clock), clock), clock);
        var input = new SearchRequest(tihek, decision, 1, new());
        try
        {
            var accepted = await client.Search(input, () => { }, CancellationToken.None);
            Require(accepted.Documents.Single() is { } item && item.KararNo == decision &&
                item.DecisionDate == date && item.Details?["decisionType"] == "İncelenemezlik",
                "The TİHEK public directory and PDF agree on the exact decision");

            clock.Now += RequestBudget.MinimumInterval;
            var outsideRange = input with { Filters = new(To: "2025-03-11") };
            var excluded = await client.Search(outsideRange, () => { }, CancellationToken.None);
            Require(excluded.Documents.Count == 0 && excluded.Total == 0,
                "An exact TİHEK decision dated only by its PDF respects the requested date range");

            clock.Now += RequestBudget.MinimumInterval;
            showChallenge = true;
            try
            {
                await client.Search(input, () => { }, CancellationToken.None);
                throw new InvalidOperationException("TİHEK verification HTML did not block the directory.");
            }
            catch (ResearchFailure error) when (error.Code == "blocked" && error.RetryAt == clock.Now + RequestBudget.ReviewInterval) { }

            Require(sent.SequenceEqual([HttpMethod.Post, HttpMethod.Get, HttpMethod.Post, HttpMethod.Get, HttpMethod.Post]),
                "TİHEK verification HTML must not trigger a PDF request");
        }
        finally
        {
            root.Delete(recursive: true);
        }

        static HttpResponseMessage Reply(byte[] bytes, string media)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue(media);
            return response;
        }
    }

    private static void CheckTihekLocalPreview(byte[] bytes, string decision, string file, string date)
    {
        var root = Directory.CreateTempSubdirectory("hukuk-tihek-local-");
        try
        {
            var path = Path.Combine(root.FullName, "renamed-tihek-copy.pdf");
            var source = RightsDecisionTables.TihekPublishedPdf(file)!.AbsoluteUri;
            File.WriteAllBytes(path, bytes);
            string[] Approved(string localPath, string url, string number, string day) =>
                [TihekDecisionPreview.Command, "--approve-pdf", localPath, "--source-pdf", url, "--decision", number, "--meeting-on", day];
            var args = Approved(path, source, decision, date);
            var result = TihekDecisionPreview.Preview(args);
            var expectedHash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            Require(result.Proof == "approved-local-tihek-pdf-header" && result.DecisionNumber == decision &&
                result.MeetingDate == new DateOnly(2025, 3, 12) && result.SelectedPublisherUrl == source && result.Sha256 == expectedHash,
                "TİHEK local matching header and selected URL");

            using var output = new StringWriter();
            using var errors = new StringWriter();
            Require(TihekDecisionPreview.Run(args, output, errors) == 0 && errors.GetStringBuilder().Length == 0 &&
                !output.ToString().Contains("example.invalid", StringComparison.Ordinal) &&
                !output.ToString().Contains(root.FullName, StringComparison.Ordinal) && root.GetFiles().Length == 1 &&
                File.ReadAllBytes(path).SequenceEqual(bytes), "TİHEK CLI omits body and path and does not write files");

            InvalidPreview(() => TihekDecisionPreview.Preview(Approved(file, source, decision, date)));
            InvalidPreview(() => TihekDecisionPreview.Preview(Approved(path, source + "?download=1", decision, date)));
            InvalidPreview(() => TihekDecisionPreview.Preview(Approved(Path.ChangeExtension(path, ".txt"), source, decision, date)));
            InvalidPreview(() => TihekDecisionPreview.Preview(Approved(path, "https://www.tihek.gov.tr/public/images/different/" + file, decision, date)));
            InvalidPreview(() => TihekDecisionPreview.Preview(Approved(path, "https://example.invalid/" + file, decision, date)));
            Changed(() => TihekDecisionPreview.Preview(Approved(path, source, "2025/125", date)));
            Changed(() => TihekDecisionPreview.Preview(Approved(path, source, decision, "2025-03-13")));
            File.WriteAllBytes(path, Bytes("not a PDF"));
            Changed(() => TihekDecisionPreview.Preview(args));
        }
        finally
        {
            foreach (var fileInfo in root.GetFiles())
                fileInfo.Delete();
            root.Delete();
        }
    }

    private static void InvalidPreview(Action call)
    {
        try { call(); }
        catch (ResearchFailure error) when (error.Code == "invalid-parameters") { return; }
        throw new InvalidOperationException("The TİHEK preview accepted an invalid approval or source URL.");
    }

    private static void InvalidQuery(Action call)
    {
        try { call(); }
        catch (ResearchFailure error) when (error.Code == "invalid-query") { return; }
        throw new InvalidOperationException("The TİHEK PDF lookup accepted an invalid locator.");
    }

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static void Require(bool condition, string scenario)
    {
        if (!condition)
            throw new InvalidOperationException(scenario);
    }

    private static void Changed(Action call)
    {
        try { call(); }
        catch (ResearchFailure error) when (error.Code == "source-changed") { return; }
        throw new InvalidOperationException("The rights decision parser accepted an unverified response.");
    }
}
