using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class DenizliTenderNoticeReader
{
    internal const string Publisher = "Denizli Büyükşehir Belediyesi";
    private const string PublisherHost = "www.denizli.bel.tr";
    private const string DateFormat = "d.M.yyyy";
    private static readonly string[] DateTimeFormats = ["d.M.yyyy - H:mm", "d.M.yyyy H:mm"];

    internal static bool IsOfficialNoticeUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort &&
        uri.UserInfo.Length == 0 && uri.IdnHost == PublisherHost && uri.Fragment.Length == 0 &&
        uri.Query == "?tip=ihale" && NoticePath().IsMatch(uri.AbsolutePath);

    internal static DenizliTenderNotice Read(byte[] bytes, string expectedIkn)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var document = new HtmlParser().ParseDocument(stream);
        var notice = RequiredElement(document, "#areaDetayIcerik");
        if (Fold(RequiredElement(notice, ".db-detay__meta .db-detay__chip").TextContent) != "ihale")
            throw Changed();

        var publishedText = RequiredElement(notice, ".db-detay__meta .db-detay__date").TextContent.Trim();
        if (!DateOnly.TryParseExact(publishedText, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var publishedOn))
            throw Changed();

        var article = RequiredElement(notice, "article.db-detay__body");
        var fields = article.QuerySelectorAll("tr").Select(row => row.Children
            .Where(cell => cell.LocalName is "td" or "th").ToArray())
            .Where(cells => cells.Length == 3 && Clean(cells[1].TextContent) == ":")
            .Select(cells => (Label: Fold(cells[0].TextContent), Value: Clean(cells[2].TextContent))).ToArray();

        string? Field(Func<string, bool> match)
        {
            var values = fields.Where(field => match(field.Label)).Select(field => field.Value).Distinct().Take(2).ToArray();
            return values switch { [] => null, [var value] => value, _ => throw Changed() };
        }

        var ikn = Field(label => label == "ihale kayit numarasi (ikn)");
        var issuer = Field(label => label == "1.1. adi");
        var title = Field(label => label is "3.1. adi" or "3.1 adi");
        var auction = ReadDateTime(Field(label => label == "2.1. tarih ve saati"));
        var kind = Fold(Field(label => label == "3.2. niteligi, turu ve miktari") ?? "");
        if (ikn != expectedIkn || issuer is null || !Fold(issuer).StartsWith("denizli buyuksehir belediye baskanligi", StringComparison.Ordinal) ||
            !SearchRequest.IsPublicQuery(title) || publishedOn > DateOnly.FromDateTime(auction) || !kind.Contains("hizmet alimi", StringComparison.Ordinal) ||
            kind.Contains("danismanlik", StringComparison.Ordinal))
            throw Changed();

        var explicitDeadline = Field(LastOfferLabel().IsMatch);
        var tiedToAuction = article.QuerySelectorAll("p").Any(paragraph => AuctionClosingClause().IsMatch(Fold(paragraph.TextContent)));
        DateTime? submissionDeadline = explicitDeadline is null ? null : ReadDateTime(explicitDeadline);
        if (submissionDeadline > auction || tiedToAuction && submissionDeadline is { } stated && stated != auction)
            throw Changed();

        return new(Publisher, expectedIkn, title!, publishedOn, auction, submissionDeadline ?? (tiedToAuction ? auction : null),
            explicitDeadline is not null ? "explicit-deadline-field" : tiedToAuction ? "clause-8-auction-time" : null);
    }

    private static IElement RequiredElement(IParentNode parent, string selector)
    {
        var matches = parent.QuerySelectorAll(selector);
        return matches.Length == 1 ? matches[0] : throw Changed();
    }

    private static DateTime ReadDateTime(string? text) =>
        DateTime.TryParseExact(text, DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            ? value : throw Changed();

    private static string Clean(string value) => Whitespace().Replace(value, " ").Trim();
    private static string Fold(string value) => SearchText.FoldTurkish(Clean(value));
    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.DenizliTenderNoticeChanged));

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\A/haber-detay-[1-9][0-9]{0,9}\z", RegexOptions.CultureInvariant)]
    private static partial Regex NoticePath();

    [GeneratedRegex(@"\A(?:[0-9]+\.[0-9]+\.? )?son teklif(?: verme)? tarihi ve saati\z", RegexOptions.CultureInvariant)]
    private static partial Regex LastOfferLabel();

    [GeneratedRegex(@"(?:^|[\s.!?])8\s*-\s*teklifler\b[^.]{0,700}\bihale tarih ve saatine kadar ekap uzerinden gonderilecektir\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex AuctionClosingClause();
}

internal sealed record DenizliTenderNotice(string Issuer, string Ikn, string Title, DateOnly PublishedOn, DateTime AuctionLocal,
    DateTime? SubmissionDeadlineLocal, string? SubmissionDeadlineEvidence);
