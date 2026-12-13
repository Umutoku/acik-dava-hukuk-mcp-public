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
        "^" + Spaces + @"*(?:[0-9]{1,2}/[0-9]{1,2}/[0-9]{4}\s+TAR[İI]HL[İI]\s+VE\s+)?" +
        @"(?:BU|[0-9]{1,6}\s+SAYILI)\s+(?:ANA\s+)?KANUNA\s+(?:[İI]ŞLENEMEYEN|EK\s+VE\s+DEĞ[İI]Ş[İI]KL[İI]K)\b",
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

        var article = Extract(text, address, start, nextHeading, appendix);
        if (article.Text.Length > 20_000)
            throw new ResearchFailure("too-large", "Maddenin metin aralığı 20.000 karakterlik araç sınırını aştı.");
        return article;
    }

    private static StatuteArticle Extract(string text, string address, int start, Match? nextHeading, Match appendix)
    {
        var end = nextHeading?.Index ?? (appendix.Success ? appendix.Index : text.Length);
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

    internal sealed record Location(string Address, int StartPage, int EndPage, string TextSha256, string Boundary,
        bool CaptionMatch);

    // A caption precedes its article in the PDF. Keep it separate from the hashed body.
    private static readonly Regex CaptionLine = new(
        @"^(?:(?:[a-zA-ZÇĞİÖŞÜ]|[IVXLCDM]+|[0-9]+)\.\s+)?[A-ZÇĞİÖŞÜ][\p{L}\p{M} ,’'()/–-]{1,145}:?[0-9]*\z",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    private static string Caption(string block, bool hierarchy = false)
    {
        var end = block.TrimEnd();
        var start = end.LastIndexOf('\n') + 1;
        var line = end[start..].Trim();
        if (!CaptionLine.IsMatch(line)) return "";
        if (!hierarchy) return line;
        // A section name may precede a short heading such as "I. Genel kural".
        for (var level = 0; level < 2 && start > 0; level++)
        {
            var previous = end[..start].TrimEnd();
            var offset = previous.LastIndexOf('\n') + 1;
            var parent = previous[offset..].Trim();
            if (!parent.Contains(". ") || !CaptionLine.IsMatch(parent)) break;
            start = offset;
        }
        return end[start..].Trim();
    }

    internal static IReadOnlyList<Location> FindContaining(string text, string query, bool partial,
        bool topic = false, CancellationToken token = default)
    {
        if (partial)
            throw new ResearchFailure("article-index-unverified", ResearchMessages.Get(ResearchMessages.IncompleteArticleSearch));
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var appendix = Appendix.Match(text);
        var main = appendix.Success ? text[..appendix.Index] : text;
        var headings = Header.Matches(main);
        if (headings.Count == 0)
            throw new ResearchFailure("article-index-unverified", ResearchMessages.Get(ResearchMessages.IncompleteArticleSearch));
        var matches = new List<Location>();
        var keys = headings.Select(h => ArticleAddress.Key(h.Groups["kind"].Value, h.Groups["number"].Value)).ToArray();
        var duplicates = keys.GroupBy(key => key).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var comparer = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        var phrase = Regex.Replace(query, @"\s+", " ").Trim();
        bool Contains(string value) => comparer.IndexOf(Regex.Replace(value, @"\s+", " "), phrase,
            System.Globalization.CompareOptions.IgnoreCase) >= 0;
        var caption = Caption(PageMarker.Replace(main[..headings[0].Index], ""), topic);
        var ranking = topic ? new StatuteTopic(query) : null;
        for (var index = 0; index < headings.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var heading = headings[index];
            var next = index + 1 == headings.Count ? null : headings[index + 1];
            var block = PageMarker.Replace(main[heading.Index..(next?.Index ?? main.Length)], "").TrimEnd();
            var currentCaption = caption;
            caption = next is null ? "" : Caption(block, topic);
            var body = block[..(block.Length - caption.Length)];
            if (ranking is not null)
            {
                ranking.Add(index, currentCaption, body);
                continue;
            }
            var captionMatch = Contains(currentCaption);
            if (!captionMatch && !Contains(body))
                continue;
            AddLocation(index, captionMatch);
        }
        if (ranking is null) return matches.OrderByDescending(m => m.CaptionMatch).ToArray();
        foreach (var hit in ranking.Best()) AddLocation(hit.Index, hit.Caption);
        return matches;

        void AddLocation(int index, bool captionMatch)
        {
            var heading = headings[index];
            var next = index + 1 == headings.Count ? null : headings[index + 1];
            var key = keys[index];
            if (duplicates.Contains(key))
                throw new ResearchFailure("article-index-unverified", ResearchMessages.Get(ResearchMessages.IncompleteArticleSearch));
            var article = Extract(text, key, heading.Index, next, appendix);
            if (topic || captionMatch || Contains(article.Text))
                matches.Add(new(key, article.StartPage, article.EndPage, article.TextSha256, article.Boundary, captionMatch));
        }
    }

    private static int PageAt(string text, int offset) =>
        int.TryParse(PageMarker.Matches(text).Cast<Match>().LastOrDefault(marker => marker.Index < offset)?
            .Groups["page"].Value, out var page) ? page : 1;
}
