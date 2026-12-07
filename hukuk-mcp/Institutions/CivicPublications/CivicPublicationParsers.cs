using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using static AcikDava.HukukMcp.CivicPublicationRecords;

namespace AcikDava.HukukMcp;

internal static partial class CivicPublicationParsers
{
    internal static Uri? ProgrammeAddress(byte[] bytes, string year)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var content = page.QuerySelector("#main") ?? page.QuerySelector("main");
        if (content is null || !page.QuerySelectorAll(".entry-title,main h1,main h2,main h3").Any(x =>
            SearchText.FoldTurkish(x.TextContent).Contains("yillik programlar", StringComparison.Ordinal)))
            throw CivicPublicationSearchClient.Changed();

        var index = new Uri(SbbIndex);
        var candidates = content.QuerySelectorAll("a[href]").Where(a => ProgrammeTitle().Match(
            SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(a.TextContent))).Groups["year"].Value == year)
            .Select(a => RegulatorPublicationMarkup.SameHostAddress(index, a, ProgrammePdfPath()))
            .Where(address => address is not null).Distinct().ToArray();
        if (candidates.Length > 1)
            throw CivicPublicationSearchClient.Unverified();
        return candidates.SingleOrDefault();
    }

    internal static Uri ProgrammeApproval(byte[] bytes, string year, DateOnly publicationDate, string issue, string approval)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var summary = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(
            page.QuerySelector(".rg-tarih")?.TextContent ?? page.QuerySelector(".card-header")?.TextContent ?? ""));
        var expected = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(page.Body?.TextContent ?? ""));
        if (!(summary.Contains($"{issue} sayili resmi gazete 1. mukerrer", StringComparison.Ordinal) ||
              expected.Contains($"{issue} sayili resmi gazete 1. mukerrer", StringComparison.Ordinal)))
            throw CivicPublicationSearchClient.Unverified();

        var needle = $"{year} yili cumhurbaskanligi yillik programinin onaylanmasi hakkinda karar (karar sayisi: {approval})";
        var links = page.QuerySelectorAll("#html-content .fihrist-item a[href]").Where(anchor =>
            SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(anchor.TextContent)).EndsWith(needle, StringComparison.Ordinal)).ToArray();
        if (links is not [var match] || !Uri.TryCreate(match.GetAttribute("href"), UriKind.Absolute, out var address) ||
            address is not { Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 } ||
            address.IdnHost is not (LegislativeSources.GazetteHost or LegislativeSources.GazetteAlias) ||
            address.AbsolutePath != publicationDate.ToString("'/eskiler/'yyyy/MM/yyyyMMdd'M1-1.pdf'", CultureInfo.InvariantCulture))
            throw CivicPublicationSearchClient.Unverified();
        return address;
    }

    internal static bool MatchesCourtFeed(byte[] bytes, string number, DateOnly date)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 262144
            });
            var channel = XDocument.Load(reader).Element("rss")?.Element("channel");
            if (channel?.Element("title")?.Value != "ECHR HUDOC Search Feed")
                throw CivicPublicationSearchClient.Changed();
            var entries = channel.Elements("item").ToArray();
            if (entries.Length > 6)
                throw CivicPublicationSearchClient.Changed();

            return entries.Count(item =>
                item.Element("link")?.Value == InhakOriginal &&
                item.Element("title")?.Value == "UZUN AND OTHERS v. TÜRKİYE" &&
                (item.Element("description")?.Value.Split(" - ", 2)[0].Split(';', StringSplitOptions.TrimEntries)
                    .Contains(number, StringComparer.Ordinal) ?? false) &&
                DateTimeOffset.TryParseExact(item.Element("pubDate")?.Value, "r", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var published) && DateOnly.FromDateTime(published.UtcDateTime) == date) == 1;
        }
        catch (XmlException)
        {
            throw CivicPublicationSearchClient.Changed();
        }
    }

    internal static CivicPdfProof VerifyPdf(string kind, string reference, byte[] bytes, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw CivicPublicationSearchClient.Unverified();
        try
        {
            using var document = PdfDocument.Open(bytes);
            if (document.NumberOfPages is < 1 or > 2000)
                throw CivicPublicationSearchClient.Unverified();
            var heading = string.Join(" ", Enumerable.Range(1, Math.Min(kind == Programme ? 5 : 1, document.NumberOfPages))
                .Select(page => PageText(document, page, cancellation)));
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (string.IsNullOrWhiteSpace(heading))
                return new(hash, false);

            return kind switch
            {
                Programme when ProgrammeCover().Match(heading).Groups["year"].Value == reference => new(hash, true),
                ElectionDecision when ElectionHeading().Match(heading).Groups["number"].Value == reference =>
                    new(hash, true, ElectionDecisionDate(document, reference, cancellation)),
                TranslatedDecision when TranslationHeading().Match(heading).Groups["number"].Value == reference =>
                    new(hash, true, TranslationDate(heading)),
                _ => throw CivicPublicationSearchClient.Unverified()
            };
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException or ResearchFailure))
        {
            throw CivicPublicationSearchClient.Unverified();
        }
    }

    private static string PageText(PdfDocument document, int page, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var physical = document.GetPage(page);
        var text = ContentOrderTextExtractor.GetText(physical);
        return SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(text[..Math.Min(text.Length, 12000)]));
    }

    private static DateOnly ElectionDecisionDate(PdfDocument document, string reference, CancellationToken cancellation)
    {
        const int DecisionPagesBeforeAnnex = 12;
        var pages = Enumerable.Range(1, Math.Min(DecisionPagesBeforeAnnex, document.NumberOfPages));
        var dates = pages.Append(document.NumberOfPages).Distinct()
            .SelectMany(page => ElectionDate().Matches(PageText(document, page, cancellation)))
            .Select(match => match.Groups["date"].Value)
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        if (dates is not [var value] || !DateOnly.TryParseExact(value, "d/M/yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) || !reference.AsSpan(0, 4).SequenceEqual(date.ToString("yyyy", CultureInfo.InvariantCulture)))
            throw CivicPublicationSearchClient.Unverified();
        return date;
    }

    private static DateOnly TranslationDate(string text)
    {
        var date = TurkishDate().Match(text);
        string[] months = ["ocak", "subat", "mart", "nisan", "mayis", "haziran", "temmuz", "agustos", "eylul", "ekim", "kasim", "aralik"];
        if (!date.Success || !int.TryParse(date.Groups["day"].Value, CultureInfo.InvariantCulture, out var day) ||
            !int.TryParse(date.Groups["year"].Value, CultureInfo.InvariantCulture, out var year))
            throw CivicPublicationSearchClient.Unverified();
        var month = Array.IndexOf(months, date.Groups["month"].Value) + 1;
        var iso = $"{year:D4}-{month:D2}-{day:D2}";
        return DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result)
            ? result : throw CivicPublicationSearchClient.Unverified();
    }

    [GeneratedRegex(@"\A(?:»\s*)?(?<year>[12][0-9]{3})\s+yili\s+(?:cumhurbaskanligi\s+yillik\s+)?programi\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ProgrammeTitle();
    [GeneratedRegex(@"\A/wp-content/uploads/[12][0-9]{3}/(?:0[1-9]|1[0-2])/[\p{L}\p{M}\p{N}._%()\-]{1,200}\.pdf\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex ProgrammePdfPath();
    [GeneratedRegex(@"\b(?<year>[12][0-9]{3})\s+yili\s+cumhurbaskanligi\s+yillik\s+programi\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ProgrammeCover();
    [GeneratedRegex(@"\byuksek\s+secim\s+kurulu\s+karar\s+no\s*:\s*(?<number>[12][0-9]{3}/[1-9][0-9]{0,8})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ElectionHeading();
    [GeneratedRegex(@"\b(?<date>[0-9]{1,2}/[0-9]{1,2}/[12][0-9]{3})\s+tarihinde\s+oy\s*birligi\s+ile\s+karar\s+verildi\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ElectionDate();
    [GeneratedRegex(@"\bavrupa\s+insan\s+haklari\s+mahkemesi\s+.*?basvuru\s+no\.?\s*:?\s*(?<number>[1-9][0-9]{0,5}/[0-9]{2})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TranslationHeading();
    [GeneratedRegex(@"\b(?<day>[0-9]{1,2})\s+(?<month>[a-z]+)\s+(?<year>[12][0-9]{3})\s+tarihinde\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TurkishDate();
}

internal sealed record CivicPdfProof(string Hash, bool Verified, DateOnly? DecisionDate = null);
