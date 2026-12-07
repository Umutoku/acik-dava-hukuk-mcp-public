using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial record ItalianEcliIdentity(string Value, int Year, int Number)
{
    private const int FirstCourtYear = 1956;

    internal static ItalianEcliIdentity Parse(string value)
    {
        var match = Pattern().Match(value);
        if (!match.Success ||
            !int.TryParse(match.Groups["year"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var year) ||
            year is < FirstCourtYear or > 2200 ||
            !int.TryParse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliItGazetteQuery));
        return new(value, year, number);
    }

    [GeneratedRegex(@"\AECLI:IT:COST:(?<year>[0-9]{4}):(?<number>[1-9][0-9]{0,3})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();
}
