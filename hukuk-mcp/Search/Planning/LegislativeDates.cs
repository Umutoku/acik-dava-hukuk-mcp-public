using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class LegislativeDates
{
    private static readonly string[] Months =
        ["ocak", "subat", "mart", "nisan", "mayis", "haziran", "temmuz", "agustos", "eylul", "ekim", "kasim", "aralik"];

    internal static string? Day(string folded)
    {
        var dates = Days().Matches(folded);
        if (dates.Count != 1) return null;
        var date = dates[0];
        if (date.Groups["iso"].Success) return date.Value;
        var month = Array.IndexOf(Months, date.Groups["month"].Value) + 1;
        var iso = $"{date.Groups["year"].Value}-{month:D2}-{date.Groups["day"].Value.PadLeft(2, '0')}";
        return SearchRequest.TryDate(iso, out _) ? iso : null;
    }

    internal static SearchFilters ParliamentRange(string folded, int? period)
    {
        var match = MonthRange().Match(folded);
        if (!match.Success) return new(Period: period);
        var first = Array.IndexOf(Months, match.Groups[2].Value) + 1;
        var last = Array.IndexOf(Months, match.Groups[3].Value) + 1;
        var year = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        if (first == 0 || last < first || year is < 1800 or > 2200) return new(Period: period);
        return new(Period: period, From: $"{year}-{first:D2}-01", To: $"{year}-{last:D2}-{DateTime.DaysInMonth(year, last):D2}");
    }

    [GeneratedRegex(@"\b(?:(?<iso>[0-9]{4}-[0-9]{2}-[0-9]{2})|(?<day>[0-9]{1,2})\s+(?<month>[a-z]+)\s+(?<year>[0-9]{4}))\b")]
    private static partial Regex Days();

    [GeneratedRegex(@"\b([0-9]{4})\s+([a-z]+)\s*(?:ve|-)\s*([a-z]+)\s+ay")]
    private static partial Regex MonthRange();

    internal static bool NeedsRange(string folded) =>
        Season().IsMatch(folded) || MonthRange().IsMatch(folded);

    [GeneratedRegex(@"\b(?:yaz|kis|ilkbahar|sonbahar)(?:in|inda|indaki|i|daki|taki| aylar\w*| donem\w*)\b")]
    private static partial Regex Season();
}
