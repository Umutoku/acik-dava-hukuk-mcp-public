using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial record RegulatorDecisionSelector(string Series, string? Number, DateOnly? Date)
{
    internal const string Communications = "board-decisions";
    internal const string BankingGazette = "official-gazette";
    internal const string BankingInstitution = "institution-publication";
    internal const string ElectricityTariff = "electricity-regulated-tariff";

    internal static RegulatorDecisionSelector? Parse(string source, string input)
    {
        if (source == RegulatorDecisionSearchClient.Btk)
        {
            var number = NormalizeCommunicationsNumber(input);
            if (BtkNumber().IsMatch(number))
                return new(Communications, number, null);
            return SearchRequest.TryDate(input, out var day) ? new(Communications, null, day) : null;
        }

        var fields = SearchText.FoldTurkish(input).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length is < 1 or > 2)
            return null;
        var series = (source, fields.Length == 1 ? "" : fields[0]) switch
        {
            (RegulatorDecisionSearchClient.Bddk, "" or "resmi-gazete") => BankingGazette,
            (RegulatorDecisionSearchClient.Bddk, "kurum") => BankingInstitution,
            (RegulatorDecisionSearchClient.Epdk, "" or "elektrik-tarife") => ElectricityTariff,
            _ => null
        };
        if (series is null)
            return null;
        var value = fields[^1];
        if ((source == RegulatorDecisionSearchClient.Epdk ? EnergyNumber() : DecisionNumber()).IsMatch(value))
            return new(series, value, null);
        return SearchRequest.TryDate(value, out var date) ? new(series, null, date) : null;
    }

    internal bool Matches(RegulatorDecisionRow row, SearchFilters filters) =>
        (Number is null || Number == (Series == Communications ? NormalizeCommunicationsNumber(row.Number) : row.Number)) &&
        (Date is null || Date == row.Date) &&
        (!SearchRequest.TryDate(filters.From, out var from) || row.Date >= from) &&
        (!SearchRequest.TryDate(filters.To, out var to) || row.Date <= to);

    [GeneratedRegex(@"\A[12][0-9]{3}/[A-Z0-9]{1,3}-[A-Z0-9]{1,8}/[1-9][0-9]{0,5}\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BtkNumber();

    [GeneratedRegex(@"\A[1-9][0-9]{0,7}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionNumber();

    private static string NormalizeCommunicationsNumber(string number) => number.ToUpperInvariant().Replace('İ', 'I');

    [GeneratedRegex(@"\A[1-9][0-9]{0,7}(?:[-/][1-9][0-9]{0,2})?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    internal static partial Regex EnergyNumber();
}
