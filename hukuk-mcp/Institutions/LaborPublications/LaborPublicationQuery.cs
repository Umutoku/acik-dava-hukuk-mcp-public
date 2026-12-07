using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial record LaborPublicationQuery(string Value, string? Kind = null, int? VersionYear = null,
    bool Archive = false, bool Directory = false)
{
    internal bool Browse => Value == "*";

    internal static LaborPublicationQuery? Parse(string source, string query)
    {
        var pieces = query.Split(':', 2, StringSplitOptions.TrimEntries);
        var value = pieces[^1];
        if (value != "*" && (value.Length is < 3 or > 120 || !value.Any(char.IsLetterOrDigit)))
            return null;
        if (source == LaborStandardsSearchClient.Kgk)
            return ParseStandard(pieces);

        var series = pieces.Length == 2 ? SearchText.FoldTurkish(pieces[0]) : "";
        return (source, series) switch
        {
            (_, "") => new(value, Archive: source == LaborStandardsSearchClient.Iskur &&
                value == LaborPublicationAddresses.IskurArchiveCircularNumber),
            (_, "genelge") => new(value, LaborPublication.Circular,
                Archive: source == LaborStandardsSearchClient.Iskur && value == LaborPublicationAddresses.IskurArchiveCircularNumber),
            (LaborStandardsSearchClient.Sgk, "yonetmelik") => new(value, LaborPublication.RegulationExcerpt),
            (LaborStandardsSearchClient.Sgk, "dizin") => new(value, LaborPublication.Circular, Directory: true),
            (LaborStandardsSearchClient.Iskur, "yonetmelik") => new(value, LaborPublication.Regulation),
            (LaborStandardsSearchClient.Iskur, "arsiv") => new(value, LaborPublication.Circular, Archive: true),
            _ => null
        };
    }

    private static LaborPublicationQuery? ParseStandard(string[] pieces)
    {
        if (pieces.Length == 2 && TryStandardYear(pieces[0], out var requestedYear))
            return new(pieces[1], LaborPublication.Standard, requestedYear);
        if (pieces.Length != 1)
            return null;
        if (TryStandardYear(pieces[0], out var year))
            return new("*", LaborPublication.Standard, year);
        return new(pieces[0], LaborPublication.Standard);
    }

    internal bool Matches(LaborPublication publication)
    {
        if (Kind is not null && Kind != publication.Kind)
            return false;
        if (Browse)
            return true;
        if (Directory && Value.Equals(publication.Number, StringComparison.OrdinalIgnoreCase))
            return true;
        if (PublicationNumber().IsMatch(Value))
            return Value == publication.Number;
        if (Kind == LaborPublication.Standard && StandardCode(Value) is { } standard)
            return standard == publication.Number;
        return SearchText.FoldTurkish(publication.Title).Contains(SearchText.FoldTurkish(Value), StringComparison.Ordinal);
    }

    internal static bool TryStandardYear(string value, out int year) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out year) && value.Length == 4 && year is >= 2013 and <= 2199;

    internal static string? StandardCode(string value)
    {
        var groups = StandardNumber().Match(SearchText.FoldTurkish(value)).Groups;
        return groups["number"].Success ? groups["kind"].Value.ToUpperInvariant() + " " + groups["number"].Value : null;
    }

    [GeneratedRegex(@"\A[12][0-9]{3}/[1-9][0-9]{0,5}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PublicationNumber();

    [GeneratedRegex(@"\A(?<kind>bds|kys|sbds|gds|ihs|kfds|kks|sugs)\s*-?\s*(?<number>[1-9][0-9]{0,3})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex StandardNumber();
}
