namespace AcikDava.HukukMcp;

internal static class LegislativeSources
{
    internal const string Law = "kanun";
    internal const string Rationale = "tbmm-gerekce";
    internal const string Committee = "tbmm-komisyon";
    internal const string History = "mevzuat-surum";
    internal const string Chain = "resmigazete-zincir";
    internal const string ParliamentHost = "www.tbmm.gov.tr";
    internal const string ParliamentCdnHost = "cdn.tbmm.gov.tr";
    internal const string Parliament = "https://" + ParliamentHost;
    internal const string CommitteeEndpoint = Parliament + "/Yasama/KomisyonRaporlari-Sonuc-Sayfa";
    internal const string GazetteHost = "resmigazete.gov.tr";
    internal const string GazetteAlias = "www." + GazetteHost;
    internal const string Gazette = "https://" + GazetteHost;
    internal const string Html = "text/html";
    internal const string Json = "application/json";
}
