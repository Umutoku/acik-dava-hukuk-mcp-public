using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class ReferencePublicationSources
{
    internal static SearchSource TranspositionRegistration { get; } =
        new(static source => source == EuTransposition);

    internal const string Mediation = "mediation-tariff";
    internal const string Expert = "expert-tariff";
    internal const string Conciliation = "conciliation-tariff";
    internal const string ConsumerThreshold = "consumer-threshold";
    internal const string LandRegistry = "land-registry-circulars";
    internal const string ForensicMedicine = "forensic-medicine-guides";
    internal const string EuTransposition = "eu-transposition";
    internal const string Canada = "canada-federal-law";
    internal const string Ecfr = "us-ecfr";

    internal const string MediationHost = "adb.adalet.gov.tr";
    internal const string ExpertHost = "bilirkisilik.adalet.gov.tr";
    internal const string ConciliationHost = "alternatifcozumler.adalet.gov.tr";
    internal const string LandRegistryHost = "www.tkgm.gov.tr";
    internal const string ForensicMedicineHost = "www.atk.gov.tr";
    private const string EuTranspositionAddress = "https://eur-lex.europa.eu/legal-content/EN/NIM/?uri=CELEX:";
    internal const string CanadaHost = "laws-lois.justice.gc.ca";
    internal const string EcfrHost = "www.ecfr.gov";
    internal const string Html = "text/html";
    internal const string Pdf = "application/pdf";
    internal const string Xml = "application/xml";
    internal const string CanadianXml = "text/xml";

    private static readonly ReferencePublication Mediation2026 = new(MediationHost,
        "/Resimler/SayfaDokuman/202512261346231902026%20Y%C4%B1l%C4%B1%20Arabuluculuk%20Asgari%20%C3%9Ccret%20Tarifesi.pdf",
        Pdf, "Adalet Bakanlığı · Arabuluculuk Daire Başkanlığı", "2026 Yılı Arabuluculuk Asgari Ücret Tarifesi",
        "2026", "2025-12-26", "2026-01-01", "33119");
    private static readonly ReferencePublication Expert2026 = new(ExpertHost,
        "/Resimler/SayfaDokuman/202512261409476202026%20Y%C4%B1l%C4%B1%20Bilirki%C5%9Filik%20Asgari%20%C3%9Ccret%20Tarifesi.pdf",
        Pdf, "Adalet Bakanlığı · Bilirkişilik Daire Başkanlığı", "2026 Yılı Bilirkişilik Asgari Ücret Tarifesi",
        "2026", "2025-12-26", "2026-01-01", "33119");
    private static readonly ReferencePublication Conciliation2026 = new(ConciliationHost,
        "/Resimler/icon/2026YiliUzlastirmaciAsgariUcretTarifesi.pdf",
        Pdf, "Adalet Bakanlığı · Alternatif Çözümler Daire Başkanlığı", "2026 Yılı Uzlaştırmacı Asgari Ücret Tarifesi",
        "2026", "2025-12-31", "2026-01-01");
    private static readonly ReferencePublication Consumer2026 = new(OfficialBudgetHosts.ConsumerCouncil,
        "/haberler/tuketici-hakem-heyetlerine-basvurularda-2026-yili-parasal-degerleri-yeniden-belirlendi",
        Html, "Ticaret Bakanlığı", "Tüketici Hakem Heyetlerine Başvurularda 2026 Yılı Parasal Değerleri Yeniden Belirlendi",
        "2026", "2025-12-29", "2026-01-01", "33116", "186.000");
    private static readonly ReferencePublication LandRegistryUpdate = new(LandRegistryHost,
        "/duyurular/20172-ve-20258-sayili-genelgelerin-guncellemesi", Html, "Tapu ve Kadastro Genel Müdürlüğü",
        "2017/2 ve 2025/8 Sayılı Genelgelerin Güncellemesi", "2017/2+2025/8", "2026-09-15",
        EvidenceMarker: "15 Eylül 2026");
    private static readonly ReferencePublication ForensicDirectory = new(ForensicMedicineHost,
        "/gerekli-formlar.html", Html, "Adli Tıp Kurumu",
        "Türk Ceza Kanunu'nda Tanımlanan Yaralama Suçlarının Adli Tıp Açısından Değerlendirilmesi", "yaralama-kilavuzu",
        EvidenceMarker: "Rapor Düzenlemede");

    internal static ReferencePublication? Fixed(string? source) => source switch
    {
        Mediation => Mediation2026,
        Expert => Expert2026,
        Conciliation => Conciliation2026,
        ConsumerThreshold => Consumer2026,
        LandRegistry => LandRegistryUpdate,
        ForensicMedicine => ForensicDirectory,
        _ => null
    };

    internal static bool Supports(string? source) =>
        Fixed(source) is not null || source is Canada or Ecfr;

    internal static string? TranspositionBrowserAddress(string? query)
    {
        var identifier = query?.Trim().ToUpperInvariant();
        return identifier is not null && Directive().IsMatch(identifier)
            ? EuTranspositionAddress + identifier
            : null;
    }

    internal static ReferencePublication? Resolve(string source, string query, SearchFilters filters)
    {
        if (Fixed(source) is { } publication)
            return publication;

        var identifier = query.ToUpperInvariant();
        if (source == Canada && CanadianAct().IsMatch(identifier))
            return new(CanadaHost, "/eng/XML/" + identifier + ".xml", CanadianXml, "Justice Laws Website", "", identifier);
        if (source == Ecfr && CfrPart().Match(query) is { Success: true } part &&
            SearchRequest.TryDate(filters.EffectiveOn, out var day) && day >= new DateOnly(2017, 1, 1))
            return new(EcfrHost, $"/api/versioner/v1/full/{day:yyyy-MM-dd}/title-{part.Groups[1].Value}.xml?part={part.Groups[2].Value}",
                Xml, "Office of the Federal Register · eCFR", "", query, VersionDate: filters.EffectiveOn!);
        return null;
    }

    [GeneratedRegex(@"\A3[0-9]{4}L[0-9]{4}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Directive();

    [GeneratedRegex(@"\A[A-Z]-[0-9]{1,3}(?:\.[0-9]{1,3})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex CanadianAct();

    [GeneratedRegex(@"\A([1-9]|[1-4][0-9]|50) ([1-9][0-9]{0,4})\z", RegexOptions.CultureInvariant)]
    private static partial Regex CfrPart();
}

internal sealed record ReferencePublication(string Host, string Path, string MediaType, string Publisher,
    string Title, string Identifier, string PublicationDate = "", string EffectiveDate = "", string GazetteIssue = "",
    string EvidenceMarker = "", string VersionDate = "")
{
    internal Uri Address => new("https://" + Host + Path);
}
