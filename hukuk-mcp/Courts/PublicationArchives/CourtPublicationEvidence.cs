using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed record CourtBulletinLocator(string File, string Number, string Month, string Title,
    string TopicMarker, string? CoverageStart = null, string? CoverageEnd = null, string? Updated = null);

internal sealed record CourtBulletinEvidence(Dictionary<string, string> Metadata);

internal sealed record AymPressNotice(string Title, string Number, string PublishedOn, string Docket,
    string DecisionDate, Guid? DecisionId);

internal static partial class CourtPublicationEvidence
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private const string DecisionPage = "/kbb/pages/search/NormDenetimi";
    private const string PdfMimeHeader = "%PDF-";
    private const int MaxBulletinPages = 150;
    private const int MaxLinkedDecisions = 6;

    internal static CourtBulletinEvidence ReadBulletin(byte[] bytes, CourtBulletinLocator selection, CancellationToken cancellation)
    {
        try
        {
            if (!bytes.AsSpan().StartsWith(Encoding.ASCII.GetBytes(PdfMimeHeader)))
                throw Changed();
            using var document = PdfDocument.Open(bytes);
            if (document.NumberOfPages is < 2 or > MaxBulletinPages)
                throw Changed();
            var cover = RegulatorPublicationMarkup.Compact(ContentOrderTextExtractor.GetText(document.GetPage(1)) + " " +
                ContentOrderTextExtractor.GetText(document.GetPage(2)));
            var result = BulletinCover(cover, selection, document.NumberOfPages);
            var links = new HashSet<string>(StringComparer.Ordinal);
            foreach (var page in document.GetPages())
            {
                cancellation.ThrowIfCancellationRequested();
                foreach (var candidate in page.GetHyperlinks().Select(link => link.Uri)
                    .Concat(BulletinTextLinks(ContentOrderTextExtractor.GetText(page))))
                    if (BulletinDecisionLink(candidate) is { } address)
                        links.Add(address);
                if (links.Count >= MaxLinkedDecisions)
                    break;
            }
            if (links.Count > 0)
            {
                result.Metadata["publisherDecisionLinks"] = JsonSerializer.Serialize(links.Order(StringComparer.Ordinal).Take(MaxLinkedDecisions).ToArray());
                result.Metadata["decisionLinkEvidence"] = "publisher-bulletin-pdf";
            }
            return result;
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    internal static CourtBulletinEvidence BulletinCover(string cover, CourtBulletinLocator selection, int pages)
    {
        var number = BulletinNumber().Match(cover);
        var month = BulletinMonth().Match(cover);
        if (!cover.Contains("KARAR BÜLTENİ", StringComparison.Ordinal) ||
            !cover.Contains("İÇTİHAT, RAPORLAMA VE İSTATİSTİK BİRİMİ", StringComparison.Ordinal) ||
            !cover.Contains(selection.TopicMarker, StringComparison.Ordinal) ||
            !number.Success || number.Groups["number"].Value != selection.Number ||
            !month.Success || !DateOnly.TryParseExact(month.Groups["year"].Value + " " + month.Groups["month"].Value + " 1",
                "yyyy MMMM d", Turkish, DateTimeStyles.None, out var issue) || issue.ToString("yyyy-MM", CultureInfo.InvariantCulture) != selection.Month)
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["documentKind"] = "danistay-decision-bulletin",
            ["proof"] = "official-bulletin-cover",
            ["bulletinNumber"] = selection.Number,
            ["publicationMonth"] = selection.Month,
            ["pdfPages"] = pages.ToString(CultureInfo.InvariantCulture)
        };
        if (selection.CoverageStart is { } from && selection.CoverageEnd is { } to)
        {
            var coverage = BulletinCoverage().Match(cover);
            var update = BulletinUpdate().Match(cover);
            if (!coverage.Success || coverage.Groups["from"].Value != from || coverage.Groups["to"].Value != to ||
                !update.Success || !RegulatorPublicationMarkup.TryDay(update.Groups["date"].Value, out var updated) ||
                Iso(updated) != selection.Updated)
                throw Changed();
            details["documentKind"] = "danistay-ictihadi-birlestirme-bulletin";
            details["coverageStartYear"] = from;
            details["coverageEndYear"] = to;
            details["editionUpdatedOn"] = Iso(updated);
        }
        return new(details);
    }

    internal static string? BulletinDecisionLink(string? raw)
    {
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps ||
            !address.IsDefaultPort || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            return null;
        var path = address.AbsolutePath;
        return address.IdnHost switch
        {
            "danistay.gov.tr" or "www.danistay.gov.tr" when DanistayUpload().IsMatch(path) => address.AbsoluteUri,
            "portal-cdn.danistay.gov.tr" when DanistayCdn().IsMatch(path) => address.AbsoluteUri,
            _ => null
        };
    }

    internal static IEnumerable<string> BulletinTextLinks(string text) =>
        // PdfPig preserves the publisher's fi glyph as a single ligature in the CDN path.
        PrintedDecisionLink().Matches(text.Replace("\uFB01", "fi", StringComparison.Ordinal)).Select(match => match.Value);

    internal static AymPressNotice ReadNotice(byte[] bytes)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var area = html.QuerySelector("main .icerikalani");
        var heading = area?.QuerySelector(".sayfabasligi");
        var article = area?.QuerySelector(".sayfaicerigi");
        var label = RegulatorPublicationMarkup.Compact(heading?.QuerySelector("#duyuru_baslik")?.TextContent ?? "");
        var published = heading?.QuerySelector(".date")?.TextContent ?? "";
        var title = RegulatorPublicationMarkup.Compact(article?.QuerySelector(":scope > p > strong")?.TextContent ?? "");
        if (label != "BASIN DUYURUSU" || !RegulatorPublicationMarkup.TryDay(published, out var publishedOn) ||
            title.Length is < 8 or > 400 || article is null || heading is null)
            throw Changed();
        var numbers = heading.QuerySelectorAll("p").Select(item => RegulatorPublicationMarkup.Compact(item.TextContent))
            .Where(value => NoticeNumber().IsMatch(value)).Distinct(StringComparer.Ordinal).ToArray();
        var summary = article.QuerySelector("table")?.TextContent ?? article.TextContent;
        var match = NoticeCitation().Match(RegulatorPublicationMarkup.Compact(summary));
        if (numbers.Length != 1 || !match.Success ||
            !RegulatorPublicationMarkup.TryDay(match.Groups["day"].Value, out var decisionDate) ||
            decisionDate > publishedOn)
            throw Changed();
        var docket = match.Groups["docket"].Value;
        var candidates = article.QuerySelectorAll("a[href]")
            .Where(link => RegulatorPublicationMarkup.Compact(link.TextContent) == "E." + docket)
            .Select(link => DecisionGuid(link.GetAttribute("href"))).Where(id => id.HasValue).Distinct().ToArray();
        if (candidates.Length > 1)
            throw Changed();
        return new(title, numbers[0], Iso(publishedOn), docket, Iso(decisionDate), candidates.SingleOrDefault());
    }

    internal static string VerifyDecision(byte[] bytes, Guid id, AymPressNotice notice)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var rows = json.RootElement.GetProperty("data");
            if (rows.GetArrayLength() != 1)
                throw Changed();
            var row = rows[0];
            var number = CourtPortalSearchClient.Field(row, "kararNo");
            if (row.GetProperty("id").GetGuid() != id ||
                CourtPortalSearchClient.Field(row, "kararTipi") != CourtDecisionSources.NormKind ||
                CourtPortalSearchClient.Field(row, "esasNo") != notice.Docket ||
                !CourtDecisionEvidence.SameDate(CourtPortalSearchClient.Field(row, "kararTarihi"), notice.DecisionDate) ||
                !CourtPortalSearchClient.IsCitation(number) || !CourtPortalSearchClient.IsPublicAymRow(row, norm: true) ||
                string.IsNullOrWhiteSpace(row.GetProperty("icerik").GetString()))
                throw Changed();
            return number;
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw Changed();
        }
    }

    private static Guid? DecisionGuid(string? href)
    {
        if (!Uri.TryCreate(href, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps ||
            address.IdnHost != OfficialBudgetHosts.Aym || address.AbsolutePath != DecisionPage ||
            !address.IsDefaultPort || address.UserInfo.Length != 0 || address.Fragment.Length != 0)
            return null;
        var match = DecisionQuery().Match(address.Query);
        if (!match.Success)
            return null;
        try
        {
            var key = match.Groups["key"].Value.Replace('-', '+').Replace('_', '/');
            var identity = Encoding.UTF8.GetString(Convert.FromBase64String(key.PadRight((key.Length + 3) / 4 * 4, '=')));
            return identity.StartsWith("kbb:", StringComparison.Ordinal) && Guid.TryParseExact(identity[4..], "D", out var id) &&
                AymDecisionReader.Link(CourtDecisionSources.NormKind, id) == address.AbsoluteUri ? id : null;
        }
        catch (FormatException) { return null; }
    }

    private static string Iso(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.CourtPublicationResponse));

    [GeneratedRegex(@"\bBülten\s*:\s*(?<number>[0-9]{1,3})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BulletinNumber();
    [GeneratedRegex(@"\b(?<year>[0-9]{4})\s*-\s*(?<month>\p{L}+)\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BulletinMonth();
    [GeneratedRegex(@"\((?<from>[0-9]{4})\s*-\s*(?<to>[0-9]{4})\)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BulletinCoverage();
    [GeneratedRegex(@"Bu bülten (?<date>[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4}) tarihinde güncellenmiştir", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BulletinUpdate();
    [GeneratedRegex(@"\AND [0-9]{1,3}/[0-9]{2,4}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NoticeNumber();
    [GeneratedRegex(@"Anayasa Mahkemesi (?<day>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4}) tarihinde\s*,?\s*E\.\s*(?<docket>[0-9]{4}/[0-9]{1,12}) numaralı dosyada", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NoticeCitation();
    [GeneratedRegex(@"\A\?id=(?<key>[A-Za-z0-9_-]{40,100})&type=NormDenetimi\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionQuery();
    [GeneratedRegex(@"\A/assets/pdf/upload/[0-9-]+\.pdf\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DanistayUpload();
    [GeneratedRegex(@"\A/assets/filemanager/upload/Karar-Bultenleri/[a-z-]{1,48}/[12][0-9]{3}-[0-9]{1,12}\.pdf\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DanistayCdn();
    [GeneratedRegex(@"https://(?:(?:www\.)?danistay\.gov\.tr/assets/pdf/upload/|portal-cdn\.danistay\.gov\.tr/assets/filemanager/upload/Karar-Bultenleri/[a-z-]{1,48}/)[0-9-]{1,40}\.pdf(?=$|[\s\p{Cc}])", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex PrintedDecisionLink();
}
