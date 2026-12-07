using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal enum IndustryPublicationKind { SeddkDecision, SeddkRegulation, SeddkCircular, Bulletin, GeographicRegistry, ManualRegistry }

internal sealed record IndustryPublicationSeries(string Key, IndustryPublicationKind Kind, string IndexUrl)
{
    internal const string PatentIndex = "https://" + OfficialBudgetHosts.TurkPatent + "/tr/bultenler";
    internal const string PatentRegistry = "https://" + OfficialBudgetHosts.TurkPatent + "/research";
    internal const string GeographicRegistry = "https://" + OfficialBudgetHosts.TurkPatentRegistry + "/veri-tabani";
    internal const string GeographicDetail = "https://" + OfficialBudgetHosts.TurkPatentRegistry + "/cografi-isaretler/";
    // 6769 sayılı Kanunun yürürlüğe girdiği ve kurumun adının değiştiği tarih.
    internal static readonly DateOnly PatentInstitutionRename = new(2017, 1, 10);
    private const string SeddkIndex = "https://" + OfficialBudgetHosts.Seddk + "/tr/mevzuat/";

    private static readonly IndustryPublicationSeries[] Insurance =
    [
        new("kurul", IndustryPublicationKind.SeddkDecision, SeddkIndex + "kurul-kararlari"),
        new("sigorta-yonetmelik", IndustryPublicationKind.SeddkRegulation, SeddkIndex + "sigortacilik/yonetmelikler"),
        new("emeklilik-yonetmelik", IndustryPublicationKind.SeddkRegulation, SeddkIndex + "bireysel-emeklilik/yonetmelikler"),
        new("katilim-yonetmelik", IndustryPublicationKind.SeddkRegulation, SeddkIndex + "katilim/yonetmelikler"),
        new("emeklilik-genelge", IndustryPublicationKind.SeddkCircular,
            SeddkIndex + "bireysel-emeklilik/genelge-teblig-ve-sektor-duyurulari")
    ];

    private static readonly IndustryPublicationSeries[] Patents =
    [
        new("bulten", IndustryPublicationKind.Bulletin, PatentIndex),
        new("marka", IndustryPublicationKind.Bulletin, PatentIndex),
        new("patent", IndustryPublicationKind.Bulletin, PatentIndex),
        new("tasarim", IndustryPublicationKind.Bulletin, PatentIndex),
        new("cografi-isaret", IndustryPublicationKind.Bulletin, PatentIndex),
        new("tebligat", IndustryPublicationKind.Bulletin, PatentIndex),
        new("sicil", IndustryPublicationKind.GeographicRegistry, GeographicRegistry),
        new("marka-sicil", IndustryPublicationKind.ManualRegistry, PatentRegistry),
        new("patent-sicil", IndustryPublicationKind.ManualRegistry, PatentRegistry),
        new("tasarim-sicil", IndustryPublicationKind.ManualRegistry, PatentRegistry)
    ];

    internal static IndustryPublicationSeries? Find(string source, string key)
    {
        var choices = source == IndustryPublicationSearchClient.Seddk ? Insurance : Patents;
        return key.Length == 0 ? choices[0] : choices.FirstOrDefault(item => item.Key == key);
    }

    internal static string? BulletinSeries(string published) => published switch
    {
        "marka" => "marka",
        "tasarim" => "tasarim",
        "patent-faydali-model" => "patent",
        "cografi-isaret-ve-geleneksel-urun" => "cografi-isaret",
        "ilanen-tebligat" => "tebligat",
        _ => null
    };
}

internal sealed partial record IndustryPublicationQuery(IndustryPublicationSeries Series, string Value, string? Number, DateOnly? Date)
{
    internal static IndustryPublicationQuery? Parse(string source, string input)
    {
        var parts = input.Split(':', 2, StringSplitOptions.TrimEntries);
        var series = IndustryPublicationSeries.Find(source, parts.Length == 1 ? "" : SearchText.FoldTurkish(parts[0]));
        if (series is null || parts[^1].Length == 0)
            return null;
        var value = parts[^1];
        var number = NumberPattern().IsMatch(value) ? value : null;
        if (series.Kind == IndustryPublicationKind.GeographicRegistry)
            return number is not null && !value.Contains('/') ? new(series, value, number, null) : null;
        if (SearchRequest.TryDate(value, out var date))
            return new(series, value, null, date);
        if (number is not null || value.Length >= 3 && value.Any(char.IsLetter))
            return new(series, value, number, null);
        return null;
    }

    internal bool Exact => Number is not null;

    internal bool Matches(IndustryPublicationRow row, SearchFilters filters) =>
        (Series.Key == "bulten" || Series.Key == row.Series) &&
        (Number is not null ? row.Number == Number : Date is not null ? row.Date == Date :
            SearchText.FoldTurkish(row.Title).Contains(SearchText.FoldTurkish(Value), StringComparison.Ordinal)) &&
        InDateRange(row, filters);

    internal static bool InDateRange(IndustryPublicationRow row, SearchFilters filters) =>
        (!SearchRequest.TryDate(filters.From, out var from) || row.Date >= from) &&
        (!SearchRequest.TryDate(filters.To, out var to) || row.Date <= to);

    internal static bool IsNumber(string value) => NumberPattern().IsMatch(value);

    [GeneratedRegex(@"\A(?:[1-9][0-9]{0,6}|[12][0-9]{3}/[1-9][0-9]{0,5})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NumberPattern();
}
