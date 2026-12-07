using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial record UyapStatuteRequest(
    string DocumentId, string LawNumber, string? ArticleFrom, string? ArticleTo,
    int? Paragraph, string? Clause, string? DocumentText)
{
    private const int MaximumRangeSpan = 9;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        var remaining = filters with { ArticleFrom = null, ArticleTo = null, Paragraph = null, Clause = null, DocumentText = null };
        if (source != UyapStatuteClient.Source)
        {
            if (remaining != filters)
                throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.UyapStatuteFilters));
            return;
        }
        if (!DocumentIdPattern().IsMatch(query) || filters.LawNumber is null || !NumberPattern().IsMatch(filters.LawNumber))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.UyapStatuteQuery));
        if (remaining with { LawNumber = null } != new SearchFilters())
            throw InvalidFilter();

        ValidateArticleSelection(From(query, filters), page);
    }

    private static void ValidateArticleSelection(UyapStatuteRequest request, int page)
    {
        if (request.ArticleFrom is null && (request.ArticleTo is not null || request.Paragraph is not null || request.Clause is not null) ||
            request.ArticleFrom is not null && page != 1 ||
            request.ArticleTo is not null && (request.Paragraph is not null || request.Clause is not null) ||
            request.Paragraph is < 1 or > 100 || request.Clause is not null && !ClausePattern().IsMatch(request.Clause) ||
            request.DocumentText is not null && (!SearchRequest.IsPublicQuery(request.DocumentText) ||
                request.DocumentText.Length < 3 || !request.DocumentText.Any(char.IsLetterOrDigit)))
            throw InvalidFilter();

        if (request.ArticleTo is not null &&
            (!TryStandardNumber(request.ArticleFrom, out var start) || !TryStandardNumber(request.ArticleTo, out var end) ||
             end < start || end - start > MaximumRangeSpan))
            throw InvalidFilter();
    }

    internal static UyapStatuteRequest From(string query, SearchFilters filters) =>
        new(query, filters.LawNumber!, ParseAddress(filters.ArticleFrom), ParseAddress(filters.ArticleTo), filters.Paragraph,
            filters.Clause?.Trim().ToLower(Turkish), filters.DocumentText?.Trim());

    internal static bool TryStandardNumber(string? address, out int number)
    {
        const string marker = "madde ";
        number = 0;
        return address?.StartsWith(marker, StringComparison.Ordinal) == true &&
            int.TryParse(address.AsSpan(marker.Length), NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private static string? ParseAddress(string? value)
    {
        if (value is null)
            return null;
        return NormalizeAddress(value) ?? throw InvalidFilter();
    }

    internal static string? NormalizeAddress(string value)
    {
        var match = AddressPattern().Match(value.Trim());
        return match.Success ? ArticleAddress.Key(match.Groups["kind"].Value, match.Groups["number"].Value) : null;
    }

    private static ResearchFailure InvalidFilter() =>
        new("invalid-query", ResearchMessages.Get(ResearchMessages.UyapStatuteFilters));

    [GeneratedRegex(@"\A[1-9][0-9]{0,9}\z", RegexOptions.CultureInvariant)]
    private static partial Regex DocumentIdPattern();
    [GeneratedRegex(@"\A[1-9][0-9]{0,5}\z", RegexOptions.CultureInvariant)]
    private static partial Regex NumberPattern();
    [GeneratedRegex(@"\A(?:(?<kind>ek|ge[cç][iİı]c[iİı]|m[uü]kerrer)[ ]+)?(?:madde[ ]+)?(?<number>[1-9][0-9]{0,4}(?:/[A-Z])?)\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddressPattern();
    [GeneratedRegex(@"\A[a-zçğıöşü]\z", RegexOptions.CultureInvariant)]
    private static partial Regex ClausePattern();
}
