using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial record StatuteMention(string Number, string? Article, string? Paragraph)
{
    private static readonly Dictionary<string, string> Codes = new()
    {
        ["hmk"] = "6100", ["tbk"] = "6098", ["tmk"] = "4721", ["tck"] = "5237",
        ["vuk"] = "213", ["iik"] = "2004", ["cmk"] = "5271", ["ttk"] = "6102",
        ["iyuk"] = "2577", ["gvk"] = "193", ["kdvk"] = "3065", ["tkhk"] = "6502"
    };

    internal string Locator => Article is null ? Number : $"{Number} {Article}";

    internal static StatuteMention? Parse(string folded, out bool ambiguous)
    {
        ambiguous = false;
        var mentions = new List<StatuteMention>();
        foreach (Match token in Law().Matches(folded))
        {
            var name = token.Groups["name"].Value;
            var number = Codes.GetValueOrDefault(name, name);
            var tail = folded[(token.Index + token.Length)..];
            var item = Provision().Match(tail);
            if (item.Success ? MoreArticles().IsMatch(tail[item.Length..]) : MalformedArticle().IsMatch(tail))
                ambiguous = true;
            if (item.Success)
            {
                var article = ArticleAddress.Key(item.Groups["kind"].Value, item.Groups["no"].Value);
                var paragraph = item.Groups["para"];
                mentions.Add(new(number, article, paragraph.Success ? paragraph.Value : null));
            }
            else
                mentions.Add(new(number, null, null));
        }
        ambiguous |= mentions.Count > 1;
        return !ambiguous && mentions.Count == 1 ? mentions[0] : null;
    }

    // A number on its own may refer to a year, a docket or a bulletin.
    [GeneratedRegex(@"\b(?<name>hmk|tbk|tmk|tck|vuk(?!-)|iik|cmk|ttk|iyuk|gvk|kdvk|tkhk|[1-9][0-9]{0,5}(?=\s+(?:sayili\s+kanun|m\.|madde\b)))\b(?:\s+sayili\s+kanun)?(?:['’](?:nin|nun|in|un|da|de|daki|deki))?")]
    private static partial Regex Law();

    [GeneratedRegex(@"\A\s+(?:(?<kind>ek|gecici|mukerrer)\s+)?(?:(?:m\.?|madde)\s*)?(?<no>[1-9][0-9]{0,4}(?:/[a-z])?)(?:/(?<para>[1-9][0-9]{0,3}))?(?![\w/])(?:\.?\s+madde\w*(?:\s+(?<para>[1-9][0-9]{0,3})\.?\s+fikra\w*)?)?")]
    private static partial Regex Provision();

    [GeneratedRegex(@"\A\s*(?:(?:,|-|–|veya\b|ve\b)\s*(?:m\.?\s*)?[0-9]+|[-.][0-9])")]
    private static partial Regex MoreArticles();

    [GeneratedRegex(@"\A\s+(?:(?:m\.?|madde)\s*)?[0-9]")]
    private static partial Regex MalformedArticle();
}
