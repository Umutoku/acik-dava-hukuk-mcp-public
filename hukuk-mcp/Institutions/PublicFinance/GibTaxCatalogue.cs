using System.Globalization;

namespace AcikDava.HukukMcp;

internal static class GibTaxCatalogue
{
    internal const string Portal = "https://" + OfficialBudgetHosts.RevenueAdministration;
    internal const string BrowserSearch = Portal + "/mevzuat/arama?tur=vergi-mevzuati";
    internal const string Legislation = "kanun";
    internal const string Circular = "sirkuler";
    internal const string Ruling = "ozelge";

    private const string IncomeTaxLaw = "Gelir Vergisi Kanunu";
    private const string TransactionTaxLaw = "Gider Vergileri Kanunu";
    private const string AccountantsLaw = "Serbest Muhasebeci Mali Müşavirlik ve Yeminli Mali Müşavirlik Kanunu";

    private static readonly GibTaxPublication[] Items =
    [
        new("445/ozelge/39148", Ruling, "6802", TransactionTaxLaw, "Konaklama vergisi",
            "Konaklama vergisinde vergiyi doğuran olay", "E-98622691-105[Konaklama Vergisi/2026]-86971",
            new(2026, 11, 4), Portal + "/mevzuat/kanun/445/ozelge/39148", AgencyId: 39148),
        new("444/sirkuler/1142", Circular, "3568", AccountantsLaw, "Yeminli mali müşavirlik",
            "Yeminli Mali Müşavirlik (YMM) Tasdik Raporlarının İbraz Süresinin Uzatılması", "YMM/2026-1",
            new(2026, 5, 21), Portal + "/mevzuat/kanun/444/sirkuler/1142", AgencyId: 1142),
        new("434/sirkuler/1132", Circular, "213", "Vergi Usul Kanunu", "Vergi usulü",
            "Vergi Usul Kanunu Sirküleri/194", "VUK-194/2025-15", new(2025, 12, 25),
            Portal + "/mevzuat/kanun/434/sirkuler/1132", AgencyId: 1132),
        new("193", Legislation, "193", IncomeTaxLaw, "Gelir vergisi",
            IncomeTaxLaw, "193", new(1961, 1, 6),
            "https://www.mevzuat.gov.tr/MevzuatMetin/1.4.193.pdf", "10700")
    ];

    internal static GibTaxPublication[] Find(SearchRequest request)
    {
        var query = SearchText.FoldTurkish(request.Query);
        var from = SearchRequest.TryDate(request.Filters.From, out var minimum) ? minimum : DateOnly.MinValue;
        var to = SearchRequest.TryDate(request.Filters.To, out var maximum) ? maximum : DateOnly.MaxValue;
        return Items.Where(item => item.PublishedOn >= from && item.PublishedOn <= to &&
            (request.Filters.LawNumber is null || request.Filters.LawNumber == item.LawNumber) &&
            item.Matches(query)).ToArray();
    }
}

internal sealed record GibTaxPublication(
    string Key, string Kind, string LawNumber, string LawTitle, string TaxType, string Title, string Number,
    DateOnly PublishedOn, string Address, string? GazetteNumber = null, int? AgencyId = null)
{
    internal string IsoDate => PublishedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    internal string RetrievalAddress => AgencyId is { } id
        ? GibTaxCatalogue.Portal + "/api/gibportal/mevzuat/" + Kind + "/findById?id=" +
          id.ToString(CultureInfo.InvariantCulture)
        : Address;

    internal bool Matches(string query) => new[] { Key, Kind, LawNumber, LawTitle, TaxType, Title, Number, IsoDate }
        .Any(value => SearchText.FoldTurkish(value).Contains(query, StringComparison.Ordinal));
}
