using System.Globalization;
using System.Security.Cryptography;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static class BulletinPdfEvidence
{
    private const string NeedsReview = "needs-review";
    private const string Unverified = "source-changed";
    private const string FullTextMatch = "bulletin-match";
    private const int MaximumSearchPages = 350;
    private const int MaximumReportedPages = 12;

    internal static SearchPage Read(byte[] bytes, BulletinIssue selected, Uri directory, SearchRequest input,
        TimeProvider clock, CancellationToken token)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw Changed();

        try
        {
            using var pdf = PdfDocument.Open(bytes);
            var series = input.Source == BulletinSources.Insurance ? input.Filters.BulletinSeries ?? BulletinSources.Newsletter : input.Source;
            var details = new Dictionary<string, string>
            {
                ["issueNumber"] = input.Query,
                ["series"] = series,
                ["indexUrl"] = directory.AbsoluteUri,
                ["pdfPages"] = pdf.NumberOfPages.ToString(CultureInfo.InvariantCulture)
            };
            if (selected.Date is not null)
                details[input.Source == BulletinSources.Advertising ? "meetingDate" : "publicationDate"] = selected.Date;
            var text = "";
            if (input.Filters.BulletinText is { } term)
            {
                var match = FindMatches(pdf, BulletinText.Normalize(term), token);
                if (match.Pages.Count == 0)
                    return new SearchPage([], 0, 1, SearchScope: input.Source);
                details["matchPages"] = string.Join(",", match.Pages.Select(page => page.ToString(CultureInfo.InvariantCulture)));
                details["scannedPages"] = match.Scanned.ToString(CultureInfo.InvariantCulture);
                text = match.Excerpt;
            }
            var record = new SearchDocument($"{input.Source}:{series}:{input.Query}", input.Source, selected.Title,
                selected.Address.AbsoluteUri, "", input.Query, "", selected.Date ?? "", clock.GetUtcNow(),
                Convert.ToHexStringLower(SHA256.HashData(bytes)), text, text.Length == 0 ? "metadata" : FullTextMatch)
                { Details = details };
            return new SearchPage([record], 1, 1, SearchScope: input.Source);
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    private static (List<int> Pages, string Excerpt, int Scanned) FindMatches(PdfDocument pdf, string term, CancellationToken token)
    {
        var pages = new List<int>();
        var excerpt = "";
        var scanned = 0;
        var hasText = false;
        foreach (var page in pdf.GetPages().Take(MaximumSearchPages))
        {
            token.ThrowIfCancellationRequested();
            scanned++;
            var text = BulletinText.Normalize(ContentOrderTextExtractor.GetText(page));
            hasText |= text.Any(char.IsLetter);
            var position = BulletinText.Turkish.CompareInfo.IndexOf(text, term, CompareOptions.IgnoreCase);
            if (position < 0)
                continue;
            pages.Add(page.Number);
            if (pages.Count == 1)
            {
                var start = Math.Max(0, position - 70);
                excerpt = text.Substring(start, Math.Min(240, text.Length - start));
            }
            if (pages.Count == MaximumReportedPages)
                break;
        }
        if (pages.Count == 0 && (!hasText || scanned < pdf.NumberOfPages))
            throw new ResearchFailure(NeedsReview, ResearchMessages.Get(ResearchMessages.InstitutionBulletinPdfSearch));
        return (pages, excerpt, scanned);
    }

    private static ResearchFailure Changed() => new(Unverified, ResearchMessages.Get(ResearchMessages.InstitutionBulletinResponse));
}
