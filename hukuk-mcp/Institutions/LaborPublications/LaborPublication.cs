using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed record LaborPublication(string Key, string Kind, string Title, Uri Address,
    string Number = "", DateOnly? DocumentDate = null, DateOnly? VersionAsOf = null,
    int? VersionYear = null, Uri? Index = null, DateOnly? PeriodFrom = null, DateOnly? PeriodTo = null,
    DateOnly? GazettePublishedOn = null, string? GazetteIssue = null)
{
    internal const string Circular = "circular";
    internal const string Regulation = "regulation";
    internal const string RegulationExcerpt = "regulation-excerpt";
    internal const string Standard = "audit-standard";
    internal const string StandardSet = "audit-standard-set";
    internal const string ManagementApproval = "management-approval-version";
    internal const string Html = "text/html";
    internal const string Pdf = "application/pdf";
    internal const string Word = RegulatorDecisionDocument.WordMediaType;

    internal string? Media => Address.AbsolutePath.EndsWith(".docx", StringComparison.OrdinalIgnoreCase) ? Word :
        Address.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || Address.AbsolutePath == LaborPublicationAddresses.SgkDownload
            ? Pdf : null;

    internal static string IsoDate(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
}

internal static class LaborPublicationAddresses
{
    internal const string SgkIndex = "https://" + OfficialBudgetHosts.SgkKaysis + "/Home/Kurum/22620739";
    internal const string SgkDownload = "/Download/DownloadFile";
    internal const string IskurIndex = "https://" + OfficialBudgetHosts.IskurPortal + "/kurumsal/bilgi-sayfalari/aktif-isgucu-dokumanlari/";
    internal const string KgkIndex = "https://" + OfficialBudgetHosts.Kgk + "/DynamicContentDetail/8147/TDS-Setleri";
    internal const string IskurCurrentCircularPath = "/medya/0w3dn5sj/guncel-mevzuatin-yayimlanmasi_ek_aktif-isgucu-hizmetlerinin-yurutulmesine-iliskin-usul-ve-esaslar-hakkinda-genelge-degisikligi_ek_degisiklikler-islenmis-aih-genelgesi.docx";
    internal const string IskurCurrentCircularNumber = "2025/1";
    internal const string IskurArchiveCircularNumber = "2024/1";
    internal const string IskurArchiveApprovalNumber = "15354006";
    private const string SgkDownloadOrigin = "https://" + OfficialBudgetHosts.Sgk + SgkDownload;
    private const string SgkArchiveOrigin = "https://" + OfficialBudgetHosts.SgkAlias + SgkDownload;
    private const string SgkHelp = "https://" + OfficialBudgetHosts.SgkHitap + "/HitapWeb/yardim";
    private const string SgkRegulationExcerpt = "https://" + OfficialBudgetHosts.SgkHitap + "/HitapWeb/dosyalar/SOSYAL_SIGORTA_ISLEMLERI_YONETMELIGI.pdf";
    private const string ActiveLaborTitle = "Aktif İşgücü Hizmetlerinin Yürütülmesine İlişkin Usul ve Esaslar Hakkında Genelge";

    internal static readonly IReadOnlyList<LaborPublication> SgkSelected =
    [
        new("2022/14", LaborPublication.Circular, "2024-2028 Dönemi Stratejik Plan Hazırlık Çalışmaları",
            new(SgkDownloadOrigin + "?d=d7f849ca-0ef3-40fe-9f79-d27685e267b1&f=071170d7-d32f-4c95-b7c0-5d208856e5d4.pdf"),
            "2022/14", new(2022, 7, 7), Index: new(SgkIndex)),
        new("2013/9", LaborPublication.Circular, "Bankalar ile İmzalanan Tahsilât ve Ödeme Protokollerinin Revizyonu",
            new(SgkArchiveOrigin + "?d=30324252-ed6e-46df-8677-a693da8169d2&f=24e08621-92de-473f-8bcb-ef4ec6f628e2.pdf"),
            "2013/9", new(2013, 2, 14), Index: new(SgkIndex)),
        new("30261-28", LaborPublication.RegulationExcerpt,
            "Sosyal Sigorta İşlemleri Yönetmeliğinde Değişiklik Yapılmasına İlişkin Yönetmelik",
            new(SgkRegulationExcerpt), Index: new(SgkHelp), GazettePublishedOn: new(2017, 12, 5), GazetteIssue: "30261")
    ];

    internal static readonly IReadOnlyList<LaborPublication> IskurArchive =
    [
        new(IskurArchiveCircularNumber, LaborPublication.Circular, ActiveLaborTitle,
            IskurArchiveDocument.Address,
            IskurArchiveCircularNumber, VersionAsOf: new(2024, 1, 22), Index: new(IskurIndex))
    ];

    internal static bool IsOfficialHttps(Uri address) => address is
        { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 };
}
