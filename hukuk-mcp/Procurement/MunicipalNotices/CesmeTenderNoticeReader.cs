using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class CesmeTenderNoticeReader
{
    private const string Publisher = "Çeşme Belediyesi";
    private const string PublisherHost = "www.cesme.bel.tr";
    private const string Header = "cesme belediye baskanligindan ilan";
    private const string DateFormat = "d.M.yyyy";
    private const string DateTimeFormat = "d.M.yyyy H:mm";
    private const string Sale = "asset-sale";
    private const string Lease = "asset-lease";
    private const string DocumentsTiedToAuction = "clause-4-auction-time";
    private const string AuctionColumn = "ihale tarihi ve saati";

    internal static string? NoticeId(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.IdnHost == PublisherHost &&
        uri.Query.Length == 0 && uri.Fragment.Length == 0 && NoticePath().Match(uri.AbsolutePath) is { Success: true } match &&
        address == uri.AbsoluteUri ? match.Groups[1].Value : null;

    internal static CesmeTenderNotice Read(byte[] bytes, string url, string id)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var document = new HtmlParser().ParseDocument(stream);
        foreach (var excluded in document.QuerySelectorAll("script, style, template, [hidden], [aria-hidden=true]"))
            excluded.Remove();
        if (document.QuerySelectorAll("link[rel='canonical']") is not [var canonical] ||
            canonical.GetAttribute("href") != url ||
            document.QuerySelectorAll("article.post > .post-content") is not [var content] ||
            content.QuerySelectorAll("h4") is not [var heading] || Fold(heading.TextContent) != Header)
            throw Changed();

        var department = Field(content, "birim:");
        if (!LocalSearchRequest.SafeText(department, 120) || Fold(Field(content, "ihale durumu:")) != "ihale" ||
            !DateOnly.TryParseExact(Field(content, "ihale tarihi:"), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw Changed();

        var paragraphs = content.QuerySelectorAll("p").Select(item => Fold(item.TextContent)).ToArray();
        var kind = (paragraphs.Any(SaleTerms().IsMatch), paragraphs.Any(LeaseTerms().IsMatch)) switch
        {
            (true, false) => Sale,
            (false, true) => Lease,
            _ => throw Changed()
        };
        var matches = kind == Sale ? SaleAuctions(content) : paragraphs.Select(paragraph => LeaseAuction().Match(paragraph)).Where(match => match.Success);
        if (matches.Select(ParseDateTime).Distinct().ToArray() is not [var auction] || DateOnly.FromDateTime(auction) != date)
            throw Changed();

        var documentDeadline = kind == Lease && paragraphs.Any(DocumentClause().IsMatch);
        return new(Publisher, id, kind, department, auction, documentDeadline ? auction : null,
            documentDeadline ? DocumentsTiedToAuction : null);
    }

    private static IEnumerable<Match> SaleAuctions(IElement content)
    {
        foreach (var table in content.QuerySelectorAll("table"))
        {
            var rows = table.QuerySelectorAll("tr").Select(row => row.Children
                .Where(cell => cell.LocalName is "td" or "th").ToArray()).ToArray();
            if (rows.Length < 2)
                continue;
            var column = Array.FindIndex(rows[0], cell => Fold(cell.TextContent) == AuctionColumn);
            if (column < 0)
                continue;
            foreach (var row in rows.Skip(1))
            {
                if (row.Length != rows[0].Length || SaleAuction().Match(Fold(row[column].TextContent)) is not { Success: true } match)
                    throw Changed();
                yield return match;
            }
        }
    }

    private static DateTime ParseDateTime(Match match) =>
        DateTime.TryParseExact(match.Groups["date"].Value + " " + match.Groups["time"].Value,
            DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : throw Changed();

    private static string Field(IElement content, string prefix)
    {
        var fields = content.QuerySelectorAll("h6").Select(item => Clean(item.TextContent))
            .Where(text => Fold(text).StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        return fields is [var field] ? field[prefix.Length..].Trim() : throw Changed();
    }

    private static string Clean(string value) => RegulatorPublicationMarkup.Compact(value);
    private static string Fold(string value) => SearchText.FoldTurkish(Clean(value));
    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.CesmeTenderNoticeChanged));

    [GeneratedRegex(@"\A/Tenders/Details/([1-9][0-9]{0,8})\z", RegexOptions.CultureInvariant)]
    private static partial Regex NoticePath();

    [GeneratedRegex(@"\b2886 sayili kanunun 35/a maddesi\b.{0,100}\bsatisi yapilacaktir\b", RegexOptions.CultureInvariant)]
    private static partial Regex SaleTerms();

    [GeneratedRegex(@"\b2886 sayili kanunun 45\. maddesi\b.{0,150}\bkiraya verilmesine iliskin ihale ilanidir\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeaseTerms();

    [GeneratedRegex(@"\A(?<date>\d{1,2}\.\d{1,2}\.\d{4})\s+saat:\s*(?<time>\d{1,2}:\d{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex SaleAuction();

    [GeneratedRegex(@"\A3\s*-\s*ihale (?<date>\d{1,2}\.\d{1,2}\.\d{4}) tarihinde.{0,45}?\bsaat:\s*(?<time>\d{1,2}:\d{2})\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex LeaseAuction();

    [GeneratedRegex(@"\A4\s*-\s*ihaleye katilmak isteyenlerin ihale gun ve saatine kadar[;:]?\z", RegexOptions.CultureInvariant)]
    private static partial Regex DocumentClause();
}

internal sealed record CesmeTenderNotice(string Issuer, string NoticeId, string NoticeKind, string Department,
    DateTime AuctionLocal, DateTime? DocumentDeadlineLocal, string? DocumentDeadlineEvidence);
