namespace AcikDava.HukukMcp;

internal static class PublicInstitutionPublications
{
    internal const string JudicialAssistance = "judicial-assistance";
    internal const string WorkPermit = "work-permit-criteria";
    internal const string Migration = "migration-publications";
    internal const string Customs = "customs-circulars";

    internal static PublicationDirectory? Find(string? source) => source switch
    {
        JudicialAssistance => new("https://" + OfficialBudgetHosts.JudicialAssistance +
            "/Home/SayfaDetay/ceza-istinabe-adli-yardimlasma-69-2-genelge",
            "Adalet Bakanlığı · Dış İlişkiler ve AB Genel Müdürlüğü", "Uluslararası Ceza İstinabe İşlemlerinde 69/2 Genelge"),
        WorkPermit => new("https://" + OfficialBudgetHosts.LabourMinistry +
            "/uigm/tr/calisma-izni/calisma-izni-degerlendirme-kriterleri/",
            "ÇSGB · Uluslararası İşgücü Genel Müdürlüğü", "Çalışma İzni Değerlendirme Kriterleri"),
        Migration => new("https://" + LegislativeSources.GazetteAlias + "/eskiler/2014/10/20141022-15.htm",
            "Resmî Gazete", "Geçici Koruma Yönetmeliği"),
        Customs => new("https://" + OfficialBudgetHosts.CustomsPublications + "/gumruk-islemleri/mevzuat/genelge/2026",
            "Ticaret Bakanlığı · Gümrükler Genel Müdürlüğü", "2026 Yılı Genelgeleri"),
        _ => null
    };
}

internal sealed record PublicationDirectory(string Url, string Publisher, string Heading);
