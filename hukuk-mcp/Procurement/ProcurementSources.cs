namespace AcikDava.HukukMcp;

internal static class ProcurementSources
{
    internal const string Decisions = "kik-decisions";
    internal const string DecisionCopy = "kik-decision-copy";
    internal const int DecisionCopyIdLength = 64;
    internal const string Tenders = "ekap-tenders";
    internal const string TenderDetail = "ekap-tender-detail";
    internal const string MebNotice = "meb-direct-procurement";
    internal const string DiyarbakirMebHost = "diyarbakir.meb.gov.tr";
    internal const string Bulletin = "ekap-bulletin";
    internal const string DirectProcurement = "ekap-direct-procurement";
    internal const string PortalHost = "ekapv2.kik.gov.tr";
    internal const string ArchiveHost = "ekap.kik.gov.tr";
    internal const string EGovernmentHost = "www.turkiye.gov.tr";
    internal const string EGovernmentQueryPrefix = "edevlet:";
    internal const string Portal = "https://" + PortalHost;
    internal const string Archive = "https://" + ArchiveHost;
    internal const string BoardPortal = Portal + "/sorgulamalar/kurul-kararlari";
    internal const string DecisionCopyUrl = Archive + "/EKAP/Vatandas/KurulKararGoster.aspx?KararId=";
    internal const string TenderPortal = Portal + "/ekap/search";
    internal const string EGovernmentTenderPortal = "https://" + EGovernmentHost + "/kik-ihale-sorgula";
    internal const string EGovernmentBoardPortal = "https://" + EGovernmentHost + "/kik-kurul-karar-sorgula";
    internal const string BulletinForm = Archive + "/ekap/ilan/bultenindirme.aspx";
    internal const string BulletinPortal = Portal + "/sorgulamalar";
    internal const string AutomationNotice = Archive + "/EKAP/DuyuruDetay.aspx?duyuruID=be4ce6d156ac49fe25143be9a4b2450717e7f7f9b1f60ef328f55e5dd016cc81";
    internal const string DirectProcurementLookup = Archive + "/EKAP/YeniIhaleArama.aspx?dt=true&qs=1";
    internal const string DirectProcurementPilot = Portal + "/ekap-dt/search";
    internal const string DirectProcurementHelp = "https://dosyalar.kik.gov.tr/genel/IhaleGovTr/Link/dogrudan-temin-duyuru-ekranina-iliskin-kilavuz.pdf";
    internal const string Html = "text/html";
    internal const string Json = "application/json";
    internal const string BulletinMedia = "ekap-bulletin-response";
    internal const string BoardService = Portal + "/b_ihalearaclari/api/KurulKararlari/GetKurulKararlari";
    internal const string TenderService = Portal + "/b_ihalearama/api/Ihale/GetListByParameters";
    internal const string NoticeService = Portal + "/b_ihalearama/api/Ilan/GetList";
    internal const string VersionHeader = "api-version";
    internal const string Version = "v1";
}
