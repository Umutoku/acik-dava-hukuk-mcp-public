using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal enum MarketPublicationKind { Circular, GeneralLetter, PrincipleDecision }

internal sealed partial record MarketPublicationQuery(
    MarketPublicationKind Kind, string? Number, string? Topic, string? FileId = null)
{
    private const string PrinciplePrefix = "i-SPK.";
    internal string PrincipleLookup => Number![PrinciplePrefix.Length..];

    internal static MarketPublicationQuery? Parse(string source, string query)
    {
        if (source == MarketPublicationSearchClient.SpkPrinciple)
        {
            if (query.StartsWith("dosya:", StringComparison.OrdinalIgnoreCase) &&
                IsPositiveNumber(query[6..].Trim()))
                return new(MarketPublicationKind.PrincipleDecision, null, null, query[6..].Trim());

            var code = PrincipleCode().Match(query);
            return code.Success
                ? new(MarketPublicationKind.PrincipleDecision, FormatPrincipleCode(code.Groups["identifier"].Value), null)
                : null;
        }

        var parts = query.Split(':', 2, StringSplitOptions.TrimEntries);
        var kind = (parts.Length == 1 ? "" : SearchText.FoldTurkish(parts[0])) switch
        {
            "" or "genelge" => MarketPublicationKind.Circular,
            "mektup" or "genel-mektup" => MarketPublicationKind.GeneralLetter,
            _ => (MarketPublicationKind?)null
        };
        if (kind is null)
            return null;
        var value = parts[^1];
        if (IsPositiveNumber(value))
            return new(kind.Value, value, null);
        return value.Length >= 3 && value.Any(char.IsLetter) ? new(kind.Value, null, value) : null;
    }

    internal bool Matches(MarketPublicationRecord row, SearchFilters filters) =>
        (Number is null || Number == row.Number) &&
        (Topic is null || SearchText.FoldTurkish(row.Title).Contains(SearchText.FoldTurkish(Topic), StringComparison.Ordinal)) &&
        (!SearchRequest.TryDate(filters.From, out var from) || row.Date >= from) &&
        (!SearchRequest.TryDate(filters.To, out var to) || row.Date <= to);

    internal static string FormatPrincipleCode(string official) => PrinciplePrefix + official.ToLowerInvariant();

    internal static bool IsPositiveNumber(string value) => PositiveNumber().IsMatch(value);

    [GeneratedRegex(@"\A[1-9][0-9]{0,6}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PositiveNumber();

    [GeneratedRegex(@"\Ai\s*-\s*spk(?:\.|\s)+(?<identifier>[0-9]{1,4}(?:\.[0-9]{1,4}){1,3}(?:\.[a-z])?)\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PrincipleCode();
}
