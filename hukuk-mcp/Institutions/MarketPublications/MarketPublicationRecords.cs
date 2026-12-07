using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed record MarketPublicationRecord(string Number, DateOnly Date, string Title, Uri Address)
{
    internal string IsoDate => Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

internal sealed record MarketPublicationDirectory(IReadOnlyList<MarketPublicationRecord> Rows, bool Bounded);

internal static class MarketPublicationAddresses
{
    internal const string TspbCirculars = "https://" + OfficialBudgetHosts.TspbPublic + "/genelgeler/";
    internal const string TspbLetters = "https://" + OfficialBudgetHosts.TspbPublic + "/genel_mektuplar/";
    internal const string TspbTerms = "https://" + OfficialBudgetHosts.TspbPublic + "/kullanim-kosullari-ve-gizlilik/";
    internal const string SpkPortal = "https://" + OfficialBudgetHosts.SpkLegislation + "/";
    internal const string SpkPrincipleFiles = SpkPortal + "api/IlkeKarari/File/";
    internal const string SpkSearch = SpkPortal + "api/Search/";
    internal const string TspbPublisher = "Türkiye Sermaye Piyasaları Birliği";
    internal const string SpkPublisher = "Sermaye Piyasası Kurulu";
}
