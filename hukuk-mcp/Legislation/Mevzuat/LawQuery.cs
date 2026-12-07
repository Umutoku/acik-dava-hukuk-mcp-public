using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record LawQuery(string? Number, string? Title, string? Article)
{
    private static readonly Regex Locator = new(
        @"\A(?<number>[1-9][0-9]{0,5})(?:\s+(?:(?<kind>ek|ge[cç][iİıI]c[iİıI]|m[uü]kerrer)\s+)?(?:madde|m\.)\s*(?<article>[1-9][0-9]{0,4}(?:/[A-Za-z])?))?\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static LawQuery Parse(string text)
    {
        var match = Locator.Match(text);
        if (match.Success)
        {
            var article = match.Groups["article"];
            return new(match.Groups["number"].Value, null,
                article.Success ? ArticleAddress.Key(match.Groups["kind"].Value, article.Value) : null);
        }

        if (!char.IsLetter(text[0]) || text.Length < 2 ||
            Regex.IsMatch(text, @"(?:^|\s)(?:madde|m\.)\s*[0-9]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            throw new ResearchFailure("invalid-query", "Başlık, kanun numarası veya “6098 madde 49” biçimini kullanın.");
        }

        return new(null, text, null);
    }
}
