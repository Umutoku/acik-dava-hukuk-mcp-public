using System.Globalization;

namespace AcikDava.HukukMcp;

internal static class CivicPublicationRecords
{
    internal const string YskPortal = "https://" + OfficialBudgetHosts.Ysk;
    internal const string YskIndex = YskPortal + "/tr/karar/liste";
    internal const string SbbPortal = "https://" + OfficialBudgetHosts.Sbb;
    internal const string SbbIndex = SbbPortal + "/yillik_programlar/";
    internal const string InhakPortal = "https://" + OfficialBudgetHosts.Inhak;
    internal const string InhakIndex = InhakPortal + "/Home/TumHaberler/3";
    internal const string InhakSample = InhakPortal + "/Home/SayfaDetay/uzun-ve-digerleri-turkiye03032026083500";
    internal const string InhakPdf = InhakPortal + "/Resimler/SayfaDokuman/20260303083512755UZUN%20AND%20OTHERS%20v.%20T%C3%9CRK%C4%B0YE.pdf";
    internal const string InhakSampleNumber = "6783/18";
    internal const string InhakOriginal = "https://hudoc.echr.coe.int/eng?i=001-242033";
    internal const string AymPortal = "https://" + OfficialBudgetHosts.AymPolitical;
    internal const string AymIndex = AymPortal + "/kbb/pages/search/SiyasiParti";
    internal const string AymEndpoint = AymPortal + "/api/core/public/search";
    internal const string YskPublisher = "Yüksek Seçim Kurulu";
    internal const string SbbPublisher = "Strateji ve Bütçe Başkanlığı";
    internal const string InhakPublisher = "Adalet Bakanlığı İnsan Hakları Dairesi Başkanlığı";
    internal const string AymPublisher = "Anayasa Mahkemesi";
    internal const string Programme = "annual-presidential-programme";
    internal const string ElectionDecision = "election-board-decision";
    internal const string TranslatedDecision = "ministry-translation-of-echr-decision";
    internal const string PoliticalDecision = "constitutional-court-political-party-decision";

    internal static string Iso(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";

    internal static (DateOnly Date, string Issue, string Approval)? ProgrammeGazette(string year) => year switch
    {
        "2026" => (new(2025, 10, 30), "33062", "10525"),
        "2027" => (new(2026, 10, 27), "33413", "11934"),
        _ => null
    };

    internal static string GazetteIndex(DateOnly date, int supplement = 1) =>
        FormattableString.Invariant($"https://{LegislativeSources.GazetteHost}/fihrist?mukerrer={supplement}&tarih={date:yyyy-MM-dd}");
}
