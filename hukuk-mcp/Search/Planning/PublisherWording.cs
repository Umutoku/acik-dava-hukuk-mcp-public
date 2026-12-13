using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class PublisherWording
{
    private static readonly (string Name, string Code)[] Names =
    [
        ("anayasa mahkemesi", "aym"),
        ("milli egitim bakanligi", "meb"),
        ("kamu ihale kurulu", "kik"),
        ("kisisel verileri koruma kurulu", "kvkk"),
        ("sosyal guvenlik kurumu", "sgk"),
        ("gelir idaresi baskanligi", "gib")
    ];

    internal static void AddNames(string folded, HashSet<string> terms)
    {
        var text = " " + Regex.Replace(folded, @"[^\p{L}0-9]+", " ") + " ";
        foreach (var (name, code) in Names)
            if (text.Contains(" " + name + " ") || text.Contains(" " + name + "nun ") ||
                text.Contains(" " + name + "nin ") || text.Contains(" " + name + "nda ") ||
                text.Contains(" " + name + "nde "))
                terms.Add(code);
    }

    // Normalize only in identifier parsers. Dates, quotations and free-text queries stay intact.
    internal static string Numbers(string text) => SlashSpacing().Replace(text, "/");
    internal static string Notices(string text) => DirectSpacing().Replace(text, "$1DT$2");

    [GeneratedRegex(@"(?<=[0-9])\s*/\s*(?=[0-9]|[a-zA-Z]{2}[.-])")]
    private static partial Regex SlashSpacing();

    [GeneratedRegex(@"(?<![\w/])([0-9]{2})\s*[Dd][Tt]\s*([1-9][0-9]{4,8})(?![\w/-])")]
    private static partial Regex DirectSpacing();

    internal static string? QuotedTopic(string text)
    {
        var matches = Quotation().Matches(text);
        return matches.Count == 1 ? matches[0].Groups["topic"].Value.Trim() : null;
    }

    [GeneratedRegex(@"(?:“(?<topic>[^“”""]{2,100})”|""(?<topic>[^“”""]{2,100})"")")]
    private static partial Regex Quotation();
}
