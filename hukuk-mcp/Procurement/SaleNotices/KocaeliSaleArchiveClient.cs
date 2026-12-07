using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class KocaeliSaleArchiveClient(OfficialTransport transport, TimeProvider clock)
{
    internal const string Source = "kocaeli-sale-archive";
    internal const string Host = "kocaeli.csb.gov.tr";
    private const string AttachmentHost = "webdosya.csb.gov.tr";
    private const string ArchivePath = "/duyurular";
    private const string Card = "a.duyurular-category-card-wrapper";
    private const string CardBody = ".duyurular-category-card-body-wrapper";
    private const int MaximumBytes = 512 * 1024;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static KocaeliSaleLocator? Locator(string input)
    {
        var pieces = SearchText.FoldTurkish(input).Split('|', StringSplitOptions.TrimEntries);
        if (pieces is not [var court, var sale, var date] || !Court().IsMatch(court) ||
            !SaleNumber().IsMatch(sale) || !SearchRequest.TryDate(date, out var published))
            return null;
        return new(court, sale, published);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var locator = Locator(request.Query) ?? throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.KocaeliSaleQuery));
        using var message = new HttpRequestMessage(HttpMethod.Get, Address(request.Page));
        message.Headers.Accept.ParseAdd(ProcurementSources.Html);
        var bytes = await transport.Fetch(message, MaximumBytes, ProcurementSources.Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        return Read(bytes, request.Page, locator, clock.GetUtcNow());
    }

    internal static Uri Address(int page) => new(page == 1
        ? $"https://{Host}{ArchivePath}"
        : $"https://{Host}{ArchivePath}/{page.ToString(CultureInfo.InvariantCulture)}");

    internal static SearchPage Read(byte[] bytes, int page, KocaeliSaleLocator locator, DateTimeOffset observedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var heading = page == 1 ? "Tüm Duyurular" : $"Duyurular / Sayfa: {page.ToString(CultureInfo.InvariantCulture)}";
        if (html.QuerySelectorAll("h4").Count(e => RegulatorPublicationMarkup.Compact(e.TextContent) == heading) != 1)
            throw Changed();

        var cards = html.QuerySelectorAll(Card);
        if (cards.Length is < 1 or > 60)
            throw Changed();

        var candidates = cards.Select(card =>
            {
                var body = card.QuerySelector(CardBody);
                var date = RegulatorPublicationMarkup.Compact(body?.QuerySelector("span")?.TextContent ?? "");
                var title = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(body?.QuerySelector("p")?.TextContent ?? ""));
                return (card, date, match: Notice().Match(title));
            })
            .Where(row => row.match.Success && (row.match.Groups["kind"].Success || row.match.Groups["immovable"].Success) &&
                row.match.Groups["number"].Value == locator.Number &&
                row.match.Groups["court"].Value == locator.Court)
            .Select(row => DateOnly.TryParseExact(row.date, "d MMMM yyyy", Turkish, DateTimeStyles.None, out var day)
                ? (row.card, day) : throw Changed())
            .Where(row => row.day == locator.Published)
            .Take(2).ToArray();

        if (candidates.Length == 0)
            return new([], 0, 1, SearchScope: Source, TotalKnown: false, HasMore: false,
                IncompleteReason: ResearchMessages.Get(ResearchMessages.KocaeliSaleCoverage));
        if (candidates is not [var unique] || !TryGetPdf(unique.card.GetAttribute("href"), out var pdf))
            throw Changed();

        var publicationDate = locator.Published.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var courtName = string.Format(Turkish, ResearchMessages.Get(ResearchMessages.KocaeliSaleCourt), FormatCourt(locator.Court));
        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-kocaeli-csb-archive-index",
            ["archiveUrl"] = Address(page).AbsoluteUri,
            ["publicationDate"] = publicationDate,
            ["documentKind"] = "historical-auction-notice",
            ["propertyKind"] = "immovable",
            ["publicationStatus"] = "metadata-only"
        };
        var result = new SearchDocument($"{Source}:{locator.Court}:{locator.Number}:{publicationDate}", Source,
            $"{ResearchMessages.Get(ResearchMessages.KocaeliSaleTitle)} · {locator.Number}", pdf.AbsoluteUri,
            courtName, "", locator.Number, "", observedAt) { Details = details };
        return new([result], 1, 1, SearchScope: Source, HasMore: false);
    }

    private static bool TryGetPdf(string? href, out Uri pdf)
    {
        if (Uri.TryCreate(href, UriKind.Absolute, out var link) && link.Scheme == Uri.UriSchemeHttps &&
            link.IdnHost == AttachmentHost && link.IsDefaultPort && link.UserInfo.Length == 0 &&
            link.Query.Length == 0 && link.Fragment.Length == 0 && PdfPath().IsMatch(link.AbsolutePath))
        {
            pdf = link;
            return true;
        }
        pdf = null!;
        return false;
    }

    private static string FormatCourt(string court)
    {
        var parts = court.Split(' ');
        var district = parts[0] switch
        {
            "korfez" => "Körfez",
            "kandira" => "Kandıra",
            "golcuk" => "Gölcük",
            "karamursel" => "Karamürsel",
            _ => Turkish.TextInfo.ToTitleCase(parts[0])
        };
        return parts.Length == 1 ? district : $"{district} {parts[1]}.";
    }

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.ProcurementResponse));

    private const string CourtPattern = @"(?:kocaeli|gebze|korfez|kandira|golcuk|karamursel)(?: [1-9][0-9]?)?";
    private const string NumberPattern = @"20[0-9]{2}/[1-9][0-9]{0,5}";

    [GeneratedRegex(@"\A" + CourtPattern + @"\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Court();

    [GeneratedRegex(@"\A" + NumberPattern + @"\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SaleNumber();

    [GeneratedRegex(@"\A(?:(?<kind>tasinmaz) satis ilani / )?(?<court>" + CourtPattern +
        @")\.? sulh hukuk (?:mahkemesi|mahk\.|mah\.)(?: satis (?:memurlugunun|memurlugu|mem\.))? (?<number>" +
        NumberPattern + @")(?: satis(?: nolu dosyasinda(?:ki)? bulunan (?<immovable>tasinmazin) satisi yapilacaktir)?| sayili (?<immovable>tasinmazin) satisi yapilacaktir)[ .…]*\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Notice();

    [GeneratedRegex(@"\A/v2/kocaeli/20[0-9]{2}/(?:0[1-9]|1[0-2])/[a-z0-9_()-][a-z0-9_.()-]{0,170}\.pdf\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PdfPath();
}

internal sealed record KocaeliSaleLocator(string Court, string Number, DateOnly Published);
