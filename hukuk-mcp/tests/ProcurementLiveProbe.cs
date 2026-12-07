using System.Net;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;
using AngleSharp.Html.Parser;
using UglyToad.PdfPig;

internal static class ProcurementLiveProbe
{
    private const string Classic = ProcurementSources.Archive + "/EKAP/Ortak/ihaleArama/index.html";
    private const string PublicNoticeCategory = "https://www.ilan.gov.tr/ilan/kategori/9/ihale-duyurulari";
    private const string PublicNoticeSearch = "https://www.ilan.gov.tr/ilan/kategori/1/emlak?adv=+M008772&currentPage=0";
    private const string PublicNoticeDetail = "https://www.ilan.gov.tr/ilan/2224864/vasita-ticari-arac-ve-ticari-hat-plaka-hatay-buyuksehir-belediyesine-ait-8-sekiz-adet-taksi-isletmeciliginin-ayri-ayri-ihale-edilecektir";
    private const string BikUyapCategory = "https://www.ilan.gov.tr/ilan/tum-ilanlar?as=UYAP";
    private const string BikUyapSample = "https://www.ilan.gov.tr/ilan/2308358/uyap-e-satis-satilik-tasinmazlar-vezirkopru-sulh-hukuk-mah-satis-memurlugu-2026-19-satis-dosyasi";
    private const string EDevletPublicSales = "https://www.turkiye.gov.tr/uyap-portali-satis-bilgi-sistemi";
    private const string PublicSales = "https://esatis.uyap.gov.tr/";
    private const string PublicSalesOptions = PublicSales + "up/giris.jsp";
    private const string PublicSalesLegacy = PublicSales + "main/esatis/index.jsp";
    private const int FormLimit = 512 * 1024;

    internal static async Task Run(string stateDirectory, string probe)
    {
        stateDirectory = Path.GetFullPath(stateDirectory);
        using var http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(8)
        });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(85));
        var token = timeout.Token;
        var clock = TimeProvider.System;
        var budget = new RequestBudget(stateDirectory, clock);
        var transport = new OfficialTransport(http, budget, clock, new(stateDirectory));
        try
        {
            if (IsSaleAccessProbe(probe))
                CheckSaleAccessClassification();
            if (probe is "bulletin-layout" or "bulletin-preliminary-2010")
            {
                var date = probe == "bulletin-layout" ? new DateOnly(2026, 9, 17) : new DateOnly(2010, 2, 4);
                var type = BulletinType.Read(probe == "bulletin-layout" ? "mal" : "danismanlik")!;
                var bytes = await new BulletinArchiveClient(transport, clock).Download(date, type, () => { }, token);
                InspectBulletin(bytes, date, type, token);
                return;
            }
            var officialPage = probe switch
            {
                "classic" => Classic,
                "direct-procurement" => ProcurementSources.DirectProcurementLookup,
                "direct-procurement-pilot" => ProcurementSources.Portal,
                "e-devlet-board" => ProcurementSources.EGovernmentBoardPortal,
                "e-devlet-tender" => ProcurementSources.EGovernmentTenderPortal,
                "audit-list" => SayistayAuditSearchClient.Origin + SayistayAuditSearchClient.CentralPath,
                "audit-cover" => "https://www.sayistay.gov.tr/reports/NrQlWJJgyJ-adalet-bakanligi",
                _ => null
            };
            if (officialPage is not null)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, officialPage);
                var html = await transport.Fetch(request, 2 * 1024 * 1024, ProcurementSources.Html, token,
                    requiresVerification: probe is "e-devlet-board" or "e-devlet-tender" ? RightsDecisionDocument.RequiresVerification : null);
                InspectForm(probe, officialPage, html);
                return;
            }

            var address = probe switch
            {
                "ilan-gov" => PublicNoticeCategory,
                "ilan-gov-search" => PublicNoticeSearch,
                "ilan-gov-detail" => PublicNoticeDetail,
                "bik-uyap-category" => BikUyapCategory,
                "bik-uyap-detail" => BikUyapSample,
                "e-devlet-esatis" => EDevletPublicSales,
                "uyap-esatis" => PublicSales,
                "uyap-esatis-options" => PublicSalesOptions,
                "uyap-esatis-legacy" => PublicSalesLegacy,
                _ => throw new ArgumentException()
            };
            // Research probes share the existing budgets without enabling a production route.
            await VisitCandidate(http, budget, address, probe, token);
        }
        catch (ResearchFailure error)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { probe, error.Code, error.RetryAt }));
            Environment.ExitCode = 1;
        }
        catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { probe, code = error is OperationCanceledException ? "timeout" : "unavailable" }));
            Environment.ExitCode = 1;
        }
    }

    private static async Task VisitCandidate(HttpClient http, RequestBudget budget, string address, string probe, CancellationToken token)
    {
        using var permit = budget.Acquire(new Uri(address).IdnHost);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        var status = response.StatusCode;
        DateTimeOffset? retryAt = null;
        if (status is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var retry = response.Headers.NonValidated.TryGetValues("Retry-After", out var values) && values.Count == 1
                ? response.Headers.RetryAfter : null;
            var now = DateTimeOffset.UtcNow;
            var deadline = retry?.Date ?? (retry?.Delta is { } wait
                ? wait > DateTimeOffset.MaxValue - now ? DateTimeOffset.MaxValue : now + wait
                : (DateTimeOffset?)null);
            if (status == HttpStatusCode.TooManyRequests || deadline is not null)
                retryAt = deadline is { } until ? permit.Defer(until) : permit.PauseForReview();
        }
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            retryAt = permit.PauseForReview();
        Console.WriteLine(JsonSerializer.Serialize(new { probe, status = (int)status, retryAt }));
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != ProcurementSources.Html)
        {
            Environment.ExitCode = 1;
            return;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var buffer = new byte[FormLimit + 1];
        var count = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, token);
        if (count > FormLimit)
            throw new IOException("Research form exceeds the byte limit.");
        InspectForm(probe, address, buffer[..count]);
    }

    private static void InspectForm(string probe, string address, byte[] html)
    {
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(html));
        var verification = document.QuerySelector("input[type=password], iframe[src*='recaptcha'], .g-recaptcha, input[name*=captcha i]") is not null;
        var forms = document.QuerySelectorAll("form").Select(form => new
        {
            method = form.GetAttribute("method"),
            localAction = Uri.TryCreate(new Uri(address), form.GetAttribute("action") ?? "", out var action) && action.GetLeftPart(UriPartial.Path) == address,
            fields = form.QuerySelectorAll("input[name], select[name]").Select(field => new
            {
                name = field.GetAttribute("name"), type = field.GetAttribute("type") ?? field.LocalName
            })
        }).ToArray();
        if (probe is "audit-list" or "audit-cover" or "direct-procurement" or "direct-procurement-pilot")
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                probe, document.Title, verification, bytes = html.Length,
                forms = document.QuerySelectorAll("form").Length,
                scripts = document.QuerySelectorAll("script[src]").Length,
                visibleCharacters = DocumentText.Html(html, CancellationToken.None).Length,
                controls = document.QuerySelectorAll("form input[name]:not([type=hidden]), form select[name]").Take(70)
                    .Select(field => new { name = field.GetAttribute("name"), id = field.Id,
                        sampleOptions = field.QuerySelectorAll("option").Take(6).Select(option => new { value = option.GetAttribute("value"), text = option.TextContent.Trim() }),
                        action = field.Closest("form")?.GetAttribute("action"), method = field.Closest("form")?.GetAttribute("method") }),
                links = document.QuerySelectorAll("a[href]").Where(link =>
                    (link.GetAttribute("href") ?? "").Contains("/reports", StringComparison.Ordinal) ||
                    link.TextContent.Contains("Doğrudan Temin", StringComparison.OrdinalIgnoreCase)).Take(20)
                    .Select(link => new { url = link.GetAttribute("href"), title = link.TextContent.Trim(), parent = link.ParentElement?.LocalName }),
                rows = document.QuerySelectorAll("tr").Where(row => row.TextContent.Contains("Doğrudan Temin Duyurusu Yayımlanmış", StringComparison.Ordinal)).Take(1)
                    .Select(row => row.Children.Select(cell => new { cell.Id, text = cell.TextContent.Trim() }))
            }));
            return;
        }
        var refresh = document.QuerySelector("meta[http-equiv=refresh i]")?.GetAttribute("content");
        var publicText = DocumentText.Html(html, CancellationToken.None);
        if (IsSaleAccessProbe(probe))
        {
            var authority = new Uri(address);
            var recordLinks = document.QuerySelectorAll("a[href*='/uyap-e-satis-']").Count(link =>
                Uri.TryCreate(authority, link.GetAttribute("href"), out var record) &&
                record.Scheme == Uri.UriSchemeHttps && record.IdnHost == authority.IdnHost && record.IsDefaultPort &&
                record.AbsolutePath.StartsWith("/ilan/", StringComparison.Ordinal));
            var state = ClassifySaleAccess(probe, publicText, recordLinks);
            Console.WriteLine(JsonSerializer.Serialize(new { probe, state, bytes = html.Length, recordLinks }));
            return;
        }
        Console.WriteLine(JsonSerializer.Serialize(new { probe, title = document.Title, verification, forms,
            refreshes = refresh is not null, scriptCount = document.QuerySelectorAll("script[src]").Length,
            publicLinks = document.QuerySelectorAll("a[href^='/ilan/'], a[href^='https://www.ilan.gov.tr/ilan/']").Length,
            confirmedNotice = probe == "ilan-gov-detail" &&
                publicText.Contains("İskenderun", StringComparison.OrdinalIgnoreCase) &&
                publicText.Contains("2224864", StringComparison.Ordinal),
            explicitEmptyResult = publicText.Contains("resmi ilan bulunamamıştır", StringComparison.OrdinalIgnoreCase) }));
    }

    private static bool IsSaleAccessProbe(string probe) => probe is
        "uyap-esatis" or "uyap-esatis-options" or "e-devlet-esatis" or "bik-uyap-category" or "bik-uyap-detail";

    private static string ClassifySaleAccess(string probe, string text, int recordLinks)
    {
        bool Contains(string value) => text.Contains(value, StringComparison.OrdinalIgnoreCase);
        if (probe == "uyap-esatis" && Contains("Kategoriye Göre Arama") && Contains("Birime Göre Arama") &&
            (Contains("İhale Bitiş Tarihi") || Contains("İhale Evrak Listesi")))
            return "sale-search-visible";
        if (Contains("kimliğinizi doğrulamadınız") || Contains("kimliğiniz doğrulandıktan sonra") ||
            Contains("SMS ile giriş") && Contains("T.C. Kimlik No"))
            return "identity-required";
        if (probe == "bik-uyap-category")
            return recordLinks == 0 ? "client-shell" : "public-notice-list";
        if (probe == "bik-uyap-detail")
            return Contains("Vezirköprü") && Contains("2026/19") && Contains("Artırma Bilgileri")
                ? "public-notice-detail" : "unverified-notice-body";
        return Contains("Adalet Bakanlığı E-Satış Portal Ekranı") && Contains("Giriş Yapınız")
            ? "service-landing" : "unverified-content";
    }

    private static void CheckSaleAccessClassification()
    {
        if (ClassifySaleAccess("bik-uyap-category", "", 0) != "client-shell" ||
            ClassifySaleAccess("bik-uyap-category", "", 1) != "public-notice-list" ||
            ClassifySaleAccess("bik-uyap-detail", "Vezirköprü 2026/19", 0) != "unverified-notice-body" ||
            ClassifySaleAccess("bik-uyap-detail", "Vezirköprü 2026/19 Artırma Bilgileri", 0) != "public-notice-detail" ||
            ClassifySaleAccess("uyap-esatis-options", "SMS ile giriş. T.C. Kimlik No", 0) != "identity-required" ||
            ClassifySaleAccess("uyap-esatis", "Adalet Bakanlığı E-Satış Portal Ekranı Giriş Yapınız", 0) != "service-landing" ||
            ClassifySaleAccess("uyap-esatis", "Kategoriye Göre Arama Birime Göre Arama İhale Evrak Listesi kimliğiniz doğrulandıktan sonra", 0) != "sale-search-visible")
            throw new InvalidOperationException("Public sale access probe misclassified synthetic evidence.");
    }

    private static void InspectBulletin(byte[] bytes, DateOnly date, BulletinType type, CancellationToken token)
    {
        if (!BulletinArchiveReader.IsArchive(bytes))
            throw BulletinArchiveReader.InvalidResponse();
        var prefix = FormattableString.Invariant($"BULTEN_{date:ddMMyyyy}_{type.FileTag}");
        using var archive = new ZipArchive(new MemoryStream(bytes, writable: false));
        var entries = archive.Entries.Where(item => item.FullName == prefix + ".pdf" || item.FullName == prefix + "_SONUC.pdf").ToArray();
        if (entries.Length == 0)
            throw BulletinArchiveReader.InvalidResponse();
        foreach (var entry in entries)
        {
            if (entry.Length is <= 0 or > 32 * 1024 * 1024)
                throw new IOException("Public bulletin exceeds the byte limit.");
            using var stream = entry.Open();
            var pdfBytes = new byte[(int)entry.Length];
            stream.ReadExactly(pdfBytes);
            using var pdf = PdfDocument.Open(pdfBytes);
            var resultFile = entry.FullName.EndsWith("_SONUC.pdf", StringComparison.Ordinal);
            var samples = BulletinNoticeClassifier.ReadBodies(pdf, resultFile, 450, token)
                .Where(notice => notice.Type is not null).DistinctBy(notice => notice.Type).ToArray();
            Console.WriteLine(JsonSerializer.Serialize(new { entry = entry.FullName, pdf.NumberOfPages, samples }));
        }
    }
}
