using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class ConsumerCouncilIndex
{
    internal const string Pdf = "pdf";
    internal const string Word = "docx";
    internal const string LegacyWord = "doc";
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static IReadOnlyList<ConsumerCouncilMeeting> Read(byte[] html, Uri index)
    {
        string markup;
        try
        {
            markup = Utf8.GetString(html);
        }
        catch (DecoderFallbackException)
        {
            throw ConsumerCouncilClient.Changed();
        }

        using var document = new HtmlParser().ParseDocument(markup);
        var links = new List<(Uri Address, string Label)>();
        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            if (TryDocumentAddress(index, anchor.GetAttribute("href"), out var address))
                links.Add((address!, anchor.TextContent));
        }

        var meetings = new List<ConsumerCouncilMeeting>();
        foreach (var link in links.GroupBy(item => item.Address))
        {
            // The publisher sometimes puts the meeting number in a separate anchor to the same document.
            var caption = SearchText.FoldTurkish(string.Join(" ", link.Select(item => item.Label))).Trim();
            var badges = MeetingLabel().Matches(caption).Select(match => (
                Number: match.Groups["number"].Value, Year: match.Groups["year"].Value)).Distinct().ToArray();
            foreach (var badge in badges)
            {
                var title = $"{badge.Number}. Tüketici Konseyi Kararları, {badge.Year}";
                var format = Path.GetExtension(Uri.UnescapeDataString(link.Key.AbsolutePath))[1..].ToLowerInvariant();
                meetings.Add(new ConsumerCouncilMeeting(link.Key, title, badge.Year, badge.Number, format));
            }
        }
        if (meetings.Count == 0)
            throw ConsumerCouncilClient.Changed();
        return meetings;
    }

    private static bool TryDocumentAddress(Uri index, string? href, out Uri? address)
    {
        if (!Uri.TryCreate(index, href, out address) || address.Scheme != Uri.UriSchemeHttps ||
            address.IdnHost != ConsumerCouncilClient.Host || !address.IsDefaultPort ||
            address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            return false;

        var path = Uri.UnescapeDataString(address.AbsolutePath);
        return !path.Contains('\\') && !path.Any(char.IsControl) && DocumentPath().IsMatch(path);
    }

    [GeneratedRegex(@"(?:^|[^0-9])(?<number>[1-9][0-9]{0,2})\s*\.\s*tuketici\s+konseyi\s+kararlari\s*,?\s*(?<year>[1-9][0-9]{3})\s+yili\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex MeetingLabel();

    [GeneratedRegex(@"\A/data/[0-9a-f]{24}/[^/]{1,200}\.(?:pdf|docx|doc)\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentPath();
}

internal sealed record ConsumerCouncilMeeting(Uri Address, string Title, string Year, string Number, string Format);
