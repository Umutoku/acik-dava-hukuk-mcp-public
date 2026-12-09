using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed partial record LocalBulletinEdition(LocalIndexGrant Grant, DateOnly Date, string Category, bool IsOutcome)
{
    private const int EditionPageLimit = 450;
    private const int MaxTextPerPage = 64_000;
    private const int PassageLength = 660;
    private const int PassageOverlap = 200;
    private const string NoticeSection = "ilan";
    private const string OutcomeSection = "sonuc";
    private const string BulletinTitle = "kamu ihale bulteni";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static LocalBulletinEdition? FromGrant(LocalIndexGrant grant)
    {
        if (!string.Equals(grant.SourceUrl, ProcurementSources.BulletinForm, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(grant.SourceUrl, ProcurementSources.BulletinPortal, StringComparison.OrdinalIgnoreCase))
            return null;
        var match = FileIdentity().Match(Path.GetFileName(grant.Path));
        if (!match.Success || !DateOnly.TryParseExact(match.Groups[1].Value, "ddMMyyyy", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date))
            return null;
        return new(grant, date, match.Groups[2].Value.ToLowerInvariant(), match.Groups[3].Success);
    }

    internal ScanResult Scan(string directory, LocalSearchRequest request, int availablePages, CancellationToken token)
    {
        var publicationDate = LocalBulletinSearch.Date(Date);
        var digest = Grant.Sha256.ToLowerInvariant();
        var section = IsOutcome ? OutcomeSection : NoticeSection;
        if (availablePages <= 0)
            return Empty("page-budget-exhausted");

        byte[] bytes;
        try { bytes = LocalIndexManifest.OpenDocument(directory, Grant, token); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Empty("approved-file-unavailable");
        }
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            return Empty("invalid-pdf");

        try
        {
            using var pdf = PdfDocument.Open(bytes);
            if (!MatchesEdition(pdf, token))
                return Empty("edition-date-unverified", pdf.NumberOfPages);
            var scanPages = Math.Min(availablePages, Math.Min(EditionPageLimit, pdf.NumberOfPages));
            var pages = new List<string>(scanPages);
            var boundaries = new List<Position>();
            var partial = scanPages < pdf.NumberOfPages;
            var bodies = BulletinNoticeClassifier.ReadBodies(pdf, false, scanPages, token,
                (_, text) =>
                {
                    partial |= string.IsNullOrWhiteSpace(text) || text.Length > MaxTextPerPage;
                    pages.Add(text[..Math.Min(text.Length, MaxTextPerPage)]);
                }, (page, offset) => boundaries.Add(new(page, offset))).ToArray();

            var terms = LocalSearchRequest.Terms(request.Query).Distinct(StringComparer.Ordinal).ToArray();
            var seen = new HashSet<(string, string)>();
            var hits = new List<LocalBulletinHit>();
            var matches = 0;
            for (var index = 0; index < bodies.Length; index++)
            {
                token.ThrowIfCancellationRequested();
                var notice = bodies[index];
                var start = new Position(notice.Page, notice.Offset);
                var end = index + 1 < bodies.Length
                    ? new Position(bodies[index + 1].Page, bodies[index + 1].Offset)
                    : new(pages.Count + 1, 0);
                var boundaryIndex = boundaries.BinarySearch(start);
                boundaryIndex = boundaryIndex < 0 ? ~boundaryIndex : boundaryIndex + 1;
                if (boundaryIndex < boundaries.Count && boundaries[boundaryIndex].CompareTo(end) < 0)
                    end = boundaries[boundaryIndex];

                var evidence = request.Mode == LocalSearchRequest.Exact
                    ? (notice.Ikn == request.Query ? ExactPassage(pages, start, end) : null)
                    : TopicPassage(pages, start, end, terms, token);
                var type = notice.Type ?? BulletinNoticeClassifier.Unverified;
                if (evidence is not { } match || !seen.Add((notice.Ikn, type)))
                    continue;
                matches++;
                if (hits.Count < request.Limit)
                    hits.Add(new(Grant.Id, notice.Ikn, publicationDate, Category, section, type,
                        notice.Page, match.Page, Grant.SourceUrl!, digest, match.Text));
            }

            return new(Coverage(partial ? "partial" : "scanned", scanPages, pdf.NumberOfPages), hits, matches);
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            return Empty("unreadable-pdf");
        }

        ScanResult Empty(string status, int? total = null) => new(Coverage(status, 0, total), [], 0);
        LocalBulletinCoverage Coverage(string status, int scanned, int? total) => new(Grant.Id, publicationDate,
            Category, section, Grant.SourceUrl!, digest, status, scanned, total);
    }

    private bool MatchesEdition(PdfDocument pdf, CancellationToken token)
    {
        var expectedDate = SearchText.FoldTurkish(Date.ToString("d MMMM yyyy", Turkish));
        var paddedDate = SearchText.FoldTurkish(Date.ToString("dd MMMM yyyy", Turkish));
        var hasTitle = false;
        var hasDate = false;
        for (var index = 1; index <= Math.Min(2, pdf.NumberOfPages); index++)
        {
            token.ThrowIfCancellationRequested();
            var text = ContentOrderTextExtractor.GetText(pdf.GetPage(index));
            var header = Space().Replace(SearchText.FoldTurkish(text[..Math.Min(text.Length, 2000)]), " ");
            hasTitle |= header.Contains(BulletinTitle, StringComparison.Ordinal);
            hasDate |= DateAndIssue().Matches(header).Any(match =>
                match.Groups[1].Value == expectedDate || match.Groups[1].Value == paddedDate);
        }
        return hasTitle && hasDate;
    }

    private static (int Page, string Text)? ExactPassage(List<string> pages, Position start, Position end)
    {
        var page = pages[start.Page - 1];
        var limit = start.Page == end.Page ? Math.Min(end.Offset, page.Length) : page.Length;
        if (start.Offset >= limit)
            return null;
        var excerpt = page.AsSpan(start.Offset, Math.Min(limit - start.Offset, PassageLength));
        return (start.Page, CleanPassage(excerpt));
    }

    private static (int Page, string Text)? TopicPassage(List<string> pages, Position start, Position end,
        string[] terms, CancellationToken token)
    {
        for (var number = start.Page; number <= Math.Min(end.Page, pages.Count); number++)
        {
            var page = pages[number - 1];
            var first = number == start.Page ? start.Offset : 0;
            var last = number == end.Page ? Math.Min(end.Offset, page.Length) : page.Length;
            for (var offset = first; offset < last; offset += PassageLength - PassageOverlap)
            {
                token.ThrowIfCancellationRequested();
                var excerpt = page.AsSpan(offset, Math.Min(last - offset, PassageLength));
                var passage = CleanPassage(excerpt);
                var words = LocalSearchRequest.Terms(passage).ToHashSet(StringComparer.Ordinal);
                if (terms.All(words.Contains))
                    return (number, passage);
            }
        }
        return null;
    }

    private static string CleanPassage(ReadOnlySpan<char> text)
    {
        if (!text.IsEmpty && char.IsLowSurrogate(text[0]))
            text = text[1..];
        if (!text.IsEmpty && char.IsHighSurrogate(text[^1]))
            text = text[..^1];
        return Space().Replace(text.ToString(), " ").Trim();
    }

    private readonly record struct Position(int Page, int Offset) : IComparable<Position>
    {
        public int CompareTo(Position other) => Page == other.Page
            ? Offset.CompareTo(other.Offset)
            : Page.CompareTo(other.Page);
    }

    internal sealed record ScanResult(LocalBulletinCoverage Coverage, IReadOnlyList<LocalBulletinHit> Hits, int TotalMatches);

    [GeneratedRegex(@"\ABULTEN_([0-9]{8})_(MAL|YAPIM|HIZMET|DANISMANLIK)(_SONUC)?\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, 100)]
    private static partial Regex FileIdentity();

    [GeneratedRegex(@"\b([0-9]{1,2} [a-z]+ 20[0-9]{2})\s*[-–—]\s*sayi\b", RegexOptions.CultureInvariant, 100)]
    private static partial Regex DateAndIssue();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Space();
}
