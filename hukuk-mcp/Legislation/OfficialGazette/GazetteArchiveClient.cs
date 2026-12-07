using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed partial class GazetteArchiveClient(OfficialTransport transport, TimeProvider clock)
{
    internal const string Source = "resmigazete";
    internal const int MaximumSupplement = 20;
    private const string Gazette = LegislativeSources.Gazette;
    private const string Pdf = "application/pdf";
    private const int MaximumBytes = 48 * 1024 * 1024;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal async Task<SearchPage> Search(SearchRequest input, Action? authorize, CancellationToken token, Uri? previousAddress = null)
    {
        var byDate = SearchRequest.TryDate(input.Query, out var day);
        int? expectedIssue = byDate ? input.Filters.IssueNumber : int.Parse(input.Query, CultureInfo.InvariantCulture);
        var supplement = input.Filters.Supplement ?? 0;
        var suffix = supplement == 0 ? "" : FormattableString.Invariant($"M{supplement}");
        var pdfUrl = byDate ? FormattableString.Invariant($"{Gazette}/eskiler/{day:yyyy/MM}/{day:yyyyMMdd}{suffix}.pdf") :
            FormattableString.Invariant($"{Gazette}/arsiv/{expectedIssue}.pdf");
        using var get = new HttpRequestMessage(HttpMethod.Get, pdfUrl);
        byte[] bytes;
        try
        {
            bytes = previousAddress is null
                ? await transport.Fetch(get, MaximumBytes, Pdf, token, authorize)
                : await transport.FetchFollowing(previousAddress, get, MaximumBytes, Pdf, token);
        }
        catch (ResearchFailure error) when (error.Code == "not-found")
        {
            return new SearchPage([], 0, 1, SearchScope: input.Source);
        }
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw Unverified();
        using var pdf = PdfDocument.Open(bytes);
        var mastheads = pdf.GetPages().Take(3).Select(page => ContentOrderTextExtractor.GetText(page));
        var heading = mastheads.SelectMany(text => IssueHeading().Matches(text).Cast<Match>())
            .FirstOrDefault(header => byDate ? Date(header.Groups["date"].Value, "d MMMM yyyy") == input.Query :
                TryIssue(header.Groups["issue"].Value, out var issue) && issue == expectedIssue);
        if (heading is null)
        {
            throw Unverified();
        }
        var supplementNumber = heading.Groups["edition"].Value;
        var printedSupplement = !heading.Groups["supplement"].Success ? 0 :
            supplementNumber.Length == 0 ? 1 : int.Parse(supplementNumber, CultureInfo.InvariantCulture);
        if (printedSupplement != supplement)
            throw Unverified();
        var issue = int.Parse(heading.Groups["issue"].Value, CultureInfo.InvariantCulture);
        if (expectedIssue is { } expected && issue != expected)
            return new SearchPage([], 0, 1, SearchScope: input.Source);
        var publicationDate = Date(heading.Groups["date"].Value, "d MMMM yyyy");
        if (publicationDate.Length == 0)
            throw Unverified();
        var issueString = issue.ToString(CultureInfo.InvariantCulture);
        var title = supplement == 0 ? $"Resmî Gazete · {issue}" : $"Resmî Gazete · {issue} · Mükerrer {supplement}";
        return new SearchPage([Record(input.Source, publicationDate + ":" + suffix, title, pdfUrl, issueString, publicationDate,
            new() { ["publicationDate"] = publicationDate, ["issueNumber"] = issueString, ["supplement"] = supplement.ToString(CultureInfo.InvariantCulture) })],
            1, 1, SearchScope: input.Source);
    }

    internal static bool TryIssue(string text, out int number) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && text.Length <= 6 && number > 0;
    private static string Date(string text, string format) =>
        DateOnly.TryParseExact(text, format, Turkish, DateTimeStyles.AllowWhiteSpaces, out var date) ?
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

    private SearchDocument Record(string source, string id, string title, string url, string docket, string date,
        Dictionary<string, string> details) =>
        new SearchDocument($"{source}:{id}", source, title, url, "", docket, "", date, clock.GetUtcNow()) { Details = details };

    private static ResearchFailure Unverified() => new("needs-review", ResearchMessages.Get(ResearchMessages.UnverifiedEvidence));

    [GeneratedRegex(@"(?im)(?<date>\b\d{1,2}\s+\p{L}+\s+\d{4})\s*(?:[-–—]|\r?\n[ \t]*\p{L}+[ \t]*\r?\n)?\s*Say[ıiİI]\s*:\s*(?<issue>\d{1,6})\b(?:[ \t\r\n]*\(?(?:(?<edition>\d{1,2})\.?[ \t]+)?(?<supplement>M[ÜU]KERRER)\b(?:[ \t]+(?<edition>\d{1,2})\b)?)?")]
    private static partial Regex IssueHeading();
}
