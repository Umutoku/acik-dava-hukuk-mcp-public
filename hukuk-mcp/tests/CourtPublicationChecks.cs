using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class CourtPublicationChecks
{
    private static readonly Guid CaseId = Guid.Parse("65a0dd4e-8336-032f-72ed-050eecae6782");

    internal static void Run()
    {
        CourtPublicationSearchClient.Validate(CourtPublicationSearchClient.Danistay, "2025-10/11", 1, new());
        CourtPublicationSearchClient.Validate(CourtPublicationSearchClient.Aym, "2025/156", 1, new());
        Expect("invalid-query", () => CourtPublicationSearchClient.Validate(CourtPublicationSearchClient.Danistay, "../11", 1, new()));
        Expect("invalid-query", () => CourtPublicationSearchClient.Validate(CourtPublicationSearchClient.Aym, "https://example.test/invalid", 1, new()));
        Expect("unsupported-filter", () => CourtPublicationSearchClient.Validate(CourtPublicationSearchClient.Aym, "2025/156", 2, new()));

        const string cover = "KARAR BÜLTENİ İÇTİHATLARI BİRLEŞTİRME KURULU KARARLARI HAKKINDA (1965 - 2024) " +
            "İÇTİHAT, RAPORLAMA VE İSTATİSTİK BİRİMİ Bülten: 2 2021-Şubat Bu bülten 09.10.2025 tarihinde güncellenmiştir.";
        var locator = new CourtBulletinLocator("sample.pdf", "2", "2021-02", "Test", "İÇTİHATLARI BİRLEŞTİRME KURULU",
            "1965", "2024", "2025-10-09");
        var result = CourtPublicationEvidence.BulletinCover(cover, locator, 30);
        Require(result.Metadata["documentKind"] == "danistay-ictihadi-birlestirme-bulletin" &&
            result.Metadata["publicationMonth"] == "2021-02" && result.Metadata["editionUpdatedOn"] == "2025-10-09");
        Expect("source-changed", () => CourtPublicationEvidence.BulletinCover(cover.Replace("2024", "2023"), locator, 30));
        Expect("source-changed", () => CourtPublicationEvidence.BulletinCover(cover.Replace("Şubat", "Ocak"), locator, 30));
        Expect("source-changed", () => CourtPublicationEvidence.ReadBulletin(Encoding.UTF8.GetBytes("<html/>"), locator, default));
        Require(CourtPublicationEvidence.BulletinDecisionLink("https://portal-cdn.danistay.gov.tr/assets/filemanager/upload/Karar-Bultenleri/on-ucuncu-daire/2024-191.pdf") is not null);
        Require(CourtPublicationEvidence.BulletinDecisionLink("https://www.danistay.gov.tr/assets/pdf/upload/2021-12-30-11-33-8300054.pdf") is not null);
        Require(CourtPublicationEvidence.BulletinDecisionLink("https://www.danistay.gov.tr/assets/pdf/upload/2021-12-30-11-33-8300054.pdf?utm=x") is null);
        Require(CourtPublicationEvidence.BulletinDecisionLink("https://www.danistay.gov.tr.evil.test/assets/pdf/upload/2021-12-30-11-33-8300054.pdf") is null);
        Require(CourtPublicationEvidence.BulletinDecisionLink("https://portal-cdn.danistay.gov.tr/assets/filemanager/upload/Karar-Bultenleri/on-ucuncu-daire/20204-1389.pdf") is null);
        Require(CourtPublicationEvidence.BulletinTextLinks("Karar: https://danistay.gov.tr/assets/pdf/upload/2021-12-30-11-33-8300054.pdf\u001f son." +
            " https://danistay.gov.tr/assets/pdf/upload/2021-12-30-11-33-8300054.pdf?bad=1")
            .Single() == "https://danistay.gov.tr/assets/pdf/upload/2021-12-30-11-33-8300054.pdf");
        Require(CourtPublicationEvidence.BulletinTextLinks(
            "https://portal-cdn.danistay.gov.tr/assets/\uFB01lemanager/upload/Karar-Bultenleri/on-ucuncu-daire/2024-191.pdf")
            .Single() == "https://portal-cdn.danistay.gov.tr/assets/filemanager/upload/Karar-Bultenleri/on-ucuncu-daire/2024-191.pdf");

        var exactLink = AymDecisionReader.Link(CourtDecisionSources.NormKind, CaseId);
        var notice = CourtPublicationEvidence.ReadNotice(Html(exactLink));
        Require(notice.DecisionId == CaseId && notice.Docket == "2025/156" &&
            notice.DecisionDate == "2026-06-04" && notice.PublishedOn == "2026-09-30" && notice.Number == "ND 21/26");
        Require(CourtPublicationEvidence.ReadNotice(Html(exactLink.Replace("https://", "http://"))).DecisionId is null);
        Require(CourtPublicationEvidence.ReadNotice(Html(exactLink + "&arbitrary=1")).DecisionId is null);
        Require(CourtPublicationEvidence.VerifyDecision(Decision(), CaseId, notice) == "2026/131");
        Expect("source-changed", () => CourtPublicationEvidence.VerifyDecision(Decision(docket: "2025/157"), CaseId, notice));
        Expect("source-changed", () => CourtPublicationEvidence.VerifyDecision(Decision(hidden: true), CaseId, notice));
        Expect("source-changed", () => CourtPublicationEvidence.VerifyDecision(Decision(content: ""), CaseId, notice));
        Console.WriteLine("Court publications OK · bulletin covers and safe issuer links · announcement versus decision dates · exact AYM full-decision evidence");
    }

    private static byte[] Html(string href) => Encoding.UTF8.GetBytes($"""
        <html><body><main><div class="icerikalani">
        <div class="sayfabasligi"><p id="duyuru_baslik">BASIN DUYURUSU</p>
        <p class="date">30.9.2026</p><p>ND 21/26</p></div>
        <div class="sayfaicerigi"><p><strong>Sentetik Norm Denetimi Duyurusu</strong></p>
        <table><tr><td>Anayasa Mahkemesi 4/6/2026 tarihinde <a href="{System.Net.WebUtility.HtmlEncode(href)}">E.2025/156</a> numaralı dosyada.</td></tr></table>
        </div></div></main></body></html>
        """);

    private static byte[] Decision(string docket = "2025/156", bool hidden = false, string content = "Sentetik karar metni.") =>
        JsonSerializer.SerializeToUtf8Bytes(new { data = new[] { new { id = CaseId, kararTipi = CourtDecisionSources.NormKind,
            esasNo = docket, kararNo = "2026/131", kararTarihi = "2026-06-04", gizlilik = hidden, icerik = content } } });

    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Court publication evidence mismatch.");
    }

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
