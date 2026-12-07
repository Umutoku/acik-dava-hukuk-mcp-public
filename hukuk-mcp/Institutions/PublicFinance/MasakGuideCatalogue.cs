using System.Globalization;

namespace AcikDava.HukukMcp;

internal static class MasakGuideCatalogue
{
    internal const string Portal = "https://masak.hmb.gov.tr/sektorel-sib-rehberleri";
    internal const string DocumentHost = "ms.hmb.gov.tr";
    internal const string GuideTitle = "Şüpheli İşlem Bildirim Rehberi";
    private const string DocumentRoot = "https://" + DocumentHost + "/uploads/sites/12/";

    private static readonly MasakGuide[] Guides =
    [
        new("banka-disi-kart", "Bankalar Dışında Banka Kartı veya Kredi Kartı Düzenleme Yetkisini Haiz Kuruluşlar",
            "MSK-RHB-ŞİB-021-1", "1.0", new(2025, 9, 12),
            DocumentRoot + "2025/09/SIB-REHBER-BANKA-DISI-KK-1.0-4d8b688f9c5e7560.pdf"),
        new("varlik-yonetimi", "Varlık Yönetim Şirketleri",
            "MSK-RHB-ŞİB-027-1", "1.0", new(2025, 9, 12),
            DocumentRoot + "2025/09/SIB-REHBER-VARLIK-YONETIM-1.0-51c2bf523a5e9a4c.pdf"),
        new("yetkili-muesseseler", "Yetkili Müesseseler",
            "MSK-RHB-ŞİB-022-2", "2.0", new(2025, 9, 12),
            DocumentRoot + "2025/09/SIB-REHBER-YETKILI-MUESSESELER-2.0-2f5cb66b78c87b88.pdf"),
        new("kripto-varlik", "Kripto Varlık Hizmet Sağlayıcıları",
            "MSK-RHB-ŞİB-010-2", "2.0", new(2024, 7, 26),
            DocumentRoot + "2024/07/KVHS-REHBER-2-0.pdf"),
        new("odeme-ve-elektronik-para", "Ödeme ve Elektronik Para Kuruluşları",
            "MSK-RHB-ŞİB-006-2", "2.0", new(2024, 6, 6),
            DocumentRoot + "2024/06/MSK-RHB-SIB-006-2.pdf"),
        new("bankalar-ve-ptt", "Bankalar ve Bankacılık Faaliyeti ile Sınırlı Olmak Üzere PTT",
            "MSK-RHB-ŞİB-001-2", "2.0", new(2024, 5, 8),
            DocumentRoot + "2024/05/MSK-RHB-SIB-001-2.pdf")
    ];

    internal static MasakGuide[] Find(string query, SearchFilters filters)
    {
        var terms = MasakGuidePdf.Compact(query);
        var from = SearchRequest.TryDate(filters.From, out var left) ? left : DateOnly.MinValue;
        var to = SearchRequest.TryDate(filters.To, out var right) ? right : DateOnly.MaxValue;
        return Guides.Where(guide => guide.VersionDate >= from && guide.VersionDate <= to && Matches(guide, terms)).ToArray();
    }

    private static bool Matches(MasakGuide guide, string query) =>
        guide.Id == query || MasakGuidePdf.Compact(guide.DocumentNumber) == query ||
        MasakGuidePdf.Compact(guide.Title).Contains(query, StringComparison.Ordinal);
}

internal sealed record MasakGuide(string Id, string Sector, string DocumentNumber, string Version,
    DateOnly VersionDate, string PdfUrl)
{
    internal string Title => $"{MasakGuideCatalogue.GuideTitle} ({Sector})";
    internal string IsoDate => VersionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
