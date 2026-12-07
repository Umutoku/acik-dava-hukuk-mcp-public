using System.Globalization;

namespace AcikDava.HukukMcp;

internal static class PaymentLegislationCatalog
{
    internal const string LawNumber = "6493";
    private const string Law = "Ödeme ve Menkul Kıymet Mutabakat Sistemleri, Ödeme Hizmetleri ve Elektronik Para Kuruluşları Hakkında Kanun";
    private const string Regulation = "Ödeme Hizmetleri ve Elektronik Para İhracı ile Ödeme Hizmeti Sağlayıcıları Hakkında Yönetmelik";
    private const string LawAddress = "https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6493.pdf";
    private const string RegulationAddress = "https://resmigazete.gov.tr/eskiler/2021/12/20211201-1.htm";
    private const string AmendmentAddress = "https://www.resmigazete.gov.tr/eskiler/2025/12/20251231-4.htm";

    internal static IReadOnlyList<PaymentLegislationItem> Items { get; } =
    [
        new(LawNumber, Law, LawAddress, "application/pdf", new(2013, 6, 27), 28690, "kanun", "consolidated"),
        new("2021-12-01", Regulation, RegulationAddress, "text/html", new(2021, 12, 1), 31676, "yonetmelik", "original"),
        new("2025-12-31", Regulation + "te Değişiklik Yapılmasına Dair Yönetmelik", AmendmentAddress, "text/html",
            new(2025, 12, 31), 33124, "yonetmelik-degisikligi", "amendment", 31676)
    ];

    internal static PaymentLegislationItem[] Find(SearchRequest input)
    {
        var query = NormalizeWords(input.Query);
        var hasDate = SearchRequest.TryDate(input.Query, out var date);
        var hasIssue = int.TryParse(input.Query, NumberStyles.None, CultureInfo.InvariantCulture, out var issue);
        var hasFrom = SearchRequest.TryDate(input.Filters.From, out var from);
        var hasTo = SearchRequest.TryDate(input.Filters.To, out var to);
        return Items.Where(item =>
            (!hasFrom || item.PublishedOn >= from) && (!hasTo || item.PublishedOn <= to) &&
            (input.Filters.IssueNumber is null || input.Filters.IssueNumber == item.Issue) &&
            (hasDate ? item.PublishedOn == date :
                hasIssue ? issue == item.Issue || input.Query == item.Key :
                NormalizeWords(item.Title).Contains(query, StringComparison.Ordinal))).ToArray();
    }

    private static string NormalizeWords(string text) =>
        string.Join(' ', SearchText.FoldTurkish(text).Replace(',', ' ')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

internal sealed record PaymentLegislationItem(string Key, string Title, string Address, string MediaType, DateOnly PublishedOn,
    int Issue, string DocumentKind, string EditionKind, int? AmendsIssue = null)
{
    internal bool IsLaw => MediaType == "application/pdf";
}
