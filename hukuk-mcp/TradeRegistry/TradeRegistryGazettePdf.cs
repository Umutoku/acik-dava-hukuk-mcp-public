using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed record TradeRegistryGazetteEvidence(string Source, string Verification, int IssueNumber,
    DateOnly PublicationDate, int PrintedPage, int PhysicalPage, int NoticeNumber, string Sha256);

internal static partial class TradeRegistryGazettePdf
{
    private const int MaximumBytes = 48 * 1024 * 1024;
    private const int MaximumPages = 1_000;
    private const int MaximumPageLetters = 40_000;
    private const double MastheadMinimumHeight = 0.86;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] DateFormats = ["d MMMM yyyy", "dd.MM.yyyy", "d.M.yyyy"];

    internal static TradeRegistryGazetteEvidence Verify(string path, TradeRegistryGazetteRequest request,
        CancellationToken cancellation, string? expectedHash = null)
    {
        if (!request.IsValid)
            throw TradeRegistryGazetteRequest.Invalid();
        if (!ValidPath(path))
            throw Unreadable();

        try
        {
            var bytes = LocalEvidenceFile.ReadFile(path, MaximumBytes, cancellation);
            var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (expectedHash is not null && sha256 != expectedHash)
                throw TradeRegistryGazetteTools.Review();
            if (!bytes.AsSpan().StartsWith("%PDF-"u8))
                throw Unreadable();
            var physicalPage = VerifyPages(bytes, request, cancellation);
            return new(TradeRegistryGazetteTools.Source, "local-pdf-metadata-match", request.IssueNumber,
                request.PublicationDate, request.PrintedPage, physicalPage, request.NoticeNumber, sha256);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw Unreadable();
        }
    }

    internal static bool ValidPath(string? value) =>
        value is { Length: > 0 and <= 1_024 } && !value.Any(char.IsControl) && LocalEvidenceFile.IsLocalPath(value) &&
        Path.GetExtension(value).Equals(LocalDocumentText.PdfExtension, StringComparison.OrdinalIgnoreCase);

    private static int VerifyPages(byte[] content, TradeRegistryGazetteRequest request, CancellationToken cancellation)
    {
        try
        {
            using var document = PdfDocument.Open(content);
            return document.NumberOfPages is >= 1 and <= MaximumPages
                ? FindPage(document, request, cancellation) : throw Unreadable();
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            // The local PDF parser does not expose one exception type for all damaged or encrypted input.
            throw Unreadable();
        }
    }

    private static int FindPage(PdfDocument document, TradeRegistryGazetteRequest request, CancellationToken cancellation)
    {
        var matchingPage = 0;
        var noticeMatches = false;
        var hasText = false;
        foreach (var page in document.GetPages())
        {
            cancellation.ThrowIfCancellationRequested();
            if (page.Letters.Count == 0)
                continue;
            if (page.Letters.Count > MaximumPageLetters)
                throw Unreadable();
            hasText = true;
            if (!MatchesMasthead(ReadMasthead(page), request))
                continue;
            if (matchingPage != 0)
                throw Unverified();
            matchingPage = page.Number;
            var body = SearchText.FoldTurkish(ContentOrderTextExtractor.GetText(page));
            noticeMatches = Notice().Matches(body).Count(match => Number(match.Groups["number"].Value, request.NoticeNumber)) == 1;
        }

        if (!hasText)
            throw new ResearchFailure("text-unavailable", ResearchMessages.Get(ResearchMessages.TradeRegistryText));
        return matchingPage != 0 && noticeMatches ? matchingPage : throw Unverified();
    }

    private static string ReadMasthead(Page page) => string.Join(' ', page.GetWords()
        .Where(word => word.BoundingBox.Bottom > page.Height * MastheadMinimumHeight)
        .GroupBy(word => Math.Round(word.BoundingBox.Bottom / 5))
        .OrderByDescending(row => row.Key)
        .SelectMany(row => row.OrderBy(word => word.BoundingBox.Left))
        .Select(word => word.Text));

    private static bool MatchesMasthead(string title, TradeRegistryGazetteRequest request)
    {
        var folded = SearchText.FoldTurkish(title);
        if (!Publisher().IsMatch(folded) || !HasNumber(Issue(), folded, request.IssueNumber) ||
            !HasNumber(PrintedPage(), folded, request.PrintedPage))
            return false;
        var dates = PublicationDay().Matches(title);
        return dates.Count == 1 && DateOnly.TryParseExact(dates[0].Value, DateFormats, Turkish,
            DateTimeStyles.AllowWhiteSpaces, out var date) && date == request.PublicationDate;
    }

    private static bool HasNumber(Regex expression, string value, int expected) =>
        expression.Matches(value) is { Count: 1 } matches && Number(matches[0].Groups["number"].Value, expected);

    private static bool Number(string value, int expected) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed == expected;

    private static ResearchFailure Unreadable() => new("local-document-unreadable",
        ResearchMessages.Get(ResearchMessages.TradeRegistryPdf));

    private static ResearchFailure Unverified() => new("identity-unverified",
        ResearchMessages.Get(ResearchMessages.TradeRegistryIdentity));

    [GeneratedRegex(@"\bturkiye\s+ticaret\s+sicili\s+gazetesi\b", RegexOptions.CultureInvariant)]
    private static partial Regex Publisher();

    [GeneratedRegex(@"\bsayi\s*:\s*(?<number>[0-9]{1,6})\b", RegexOptions.CultureInvariant)]
    private static partial Regex Issue();

    [GeneratedRegex(@"\bsayfa\s*:\s*(?<number>[0-9]{1,5})\b", RegexOptions.CultureInvariant)]
    private static partial Regex PrintedPage();

    // Registration and resolution dates may also appear directly beneath the masthead.
    [GeneratedRegex(@"\b(?:[0-9]{1,2}\s+\p{L}{3,8}\s+[0-9]{4}|[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})\b(?=\s*[-–—]?\s*(?i:SAY[ıiİI])\s*:)", RegexOptions.CultureInvariant)]
    private static partial Regex PublicationDay();

    [GeneratedRegex(@"\bilan\s+sira\s+no\s*:\s*(?<number>[0-9]{1,9})\b(?![/.-][0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex Notice();
}
