using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class StatuteArticleExtractor
{
    private const string Spaces = @"[\t \u00a0]";
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline;
    private static readonly Regex Header = new(
        "^" + Spaces + @"*(?:(?<kind>ek|ge[cç][iİıI]c[iİıI]|m[uü]kerrer)" + Spaces + @"+)?madde" + Spaces +
        @"+(?<number>[1-9][0-9]{0,4}(?:/[A-Z])?)" + Spaces + @"*[-–—:]", Flags, TimeSpan.FromMilliseconds(300));
    private static readonly Regex Appendix = new(
        @"^\s*(?:(?:BU|[0-9]{1,6} SAYILI)\s+KANUNA\s+(?:[İI]ŞLENEMEYEN|EK\s+VE\s+DEĞ[İI]Ş[İI]KL[İI]K))\b",
        Flags, TimeSpan.FromMilliseconds(300));
    private static readonly Regex PageMarker = new(
        @"^\[Sayfa (?<page>[0-9]+)\][\t ]*$", RegexOptions.CultureInvariant | RegexOptions.Multiline);
    private static readonly Regex FollowingCaption = new(
        @"(?:\A|(?<=\n))[\t\p{Zs}]*(?:[A-ZÇĞİÖŞÜ]|[IVXLCDM]+)\.[\t\p{Zs}]+[^\n.!?]+(?:\n[\t\p{Zs}]*(?:(?:[A-ZÇĞİÖŞÜ]|[IVXLCDM]+)\.[\t\p{Zs}]+[^\n.!?]+|\[Sayfa [0-9]+\])|\n[\t\p{Zs}]*)*\s*\z",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));

    internal static StatuteArticle? Find(string text, string address, bool partial)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var appendix = Appendix.Match(text);
        var statuteEnd = appendix.Success ? appendix.Index : text.Length;
        var headings = Header.Matches(text[..statuteEnd]);
        var matches = headings.Cast<Match>().Where(header =>
            ArticleAddress.Key(header.Groups["kind"].Value, header.Groups["number"].Value) == address).ToArray();

        if (matches.Length == 0 && !partial && headings.Count > 0)
        {
            return null;
        }

        if (matches.Length != 1)
        {
            throw new ResearchFailure("article-index-unverified", "Madde başlığı tekil ve eksiksiz olarak doğrulanamadı.");
        }

        var match = matches[0];
        var start = match.Index;
        var nextHeading = headings.Cast<Match>().FirstOrDefault(heading => heading.Index > start);
        if (partial && nextHeading is null && !appendix.Success)
        {
            throw new ResearchFailure("article-index-unverified", "Kısmi belge çıkarımında maddenin sonu doğrulanamadı.");
        }

        var end = nextHeading?.Index ?? statuteEnd;
        if (nextHeading is not null)
        {
            var caption = FollowingCaption.Match(text[start..end]);
            if (caption.Success && PageMarker.Replace(text.Substring(start, caption.Index), "").TrimEnd().EndsWith(".", StringComparison.Ordinal))
            {
                end = start + caption.Index;
            }
        }

        var textInterval = text[start..end];
        var article = PageMarker.Replace(textInterval, "").Trim();
        if (article.Length > 20_000)
        {
            throw new ResearchFailure("too-large", "Maddenin metin aralığı 20.000 karakterlik araç sınırını aştı.");
        }

        var lastContent = start + textInterval.TrimEnd().Length - 1;
        var trailingPage = PageMarker.Matches(textInterval.TrimEnd()).Cast<Match>().LastOrDefault();
        if (trailingPage is not null && textInterval.AsSpan(trailingPage.Index + trailingPage.Length).Trim().IsEmpty)
        {
            lastContent = start + trailingPage.Index - 1;
        }

        var boundary = nextHeading is not null ? "next-article-heading" : appendix.Success ? "appendix" : "document-end";
        return new StatuteArticle(address, article, PageAt(text, start), PageAt(text, lastContent),
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(article))), boundary);
    }

    internal static IReadOnlyList<StatuteArticle> FindContaining(string text, string query, bool partial)
    {
        if (partial)
            throw new ResearchFailure("article-index-unverified", ResearchMessages.Get(ResearchMessages.IncompleteArticleSearch));
        var appendix = Appendix.Match(text);
        var main = appendix.Success ? text[..appendix.Index] : text;
        var headings = Header.Matches(main);
        if (headings.Count == 0)
            throw new ResearchFailure("article-index-unverified", ResearchMessages.Get(ResearchMessages.IncompleteArticleSearch));
        var matches = new List<StatuteArticle>();
        var comparer = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        var phrase = Regex.Replace(query, @"\s+", " ").Trim();
        for (var index = 0; index < headings.Count; index++)
        {
            var heading = headings[index];
            var next = index + 1 == headings.Count ? main.Length : headings[index + 1].Index;
            var block = Regex.Replace(PageMarker.Replace(main[heading.Index..next], ""), @"\s+", " ");
            if (comparer.IndexOf(block, phrase, System.Globalization.CompareOptions.IgnoreCase) < 0)
                continue;
            var key = ArticleAddress.Key(heading.Groups["kind"].Value, heading.Groups["number"].Value);
            var article = Find(text, key, false)!;
            if (comparer.IndexOf(Regex.Replace(article.Text, @"\s+", " "), phrase,
                System.Globalization.CompareOptions.IgnoreCase) >= 0)
                matches.Add(article);
        }
        return matches;
    }

    private static int PageAt(string text, int offset) =>
        int.TryParse(PageMarker.Matches(text).Cast<Match>().LastOrDefault(marker => marker.Index < offset)?
            .Groups["page"].Value, out var page) ? page : 1;
}
