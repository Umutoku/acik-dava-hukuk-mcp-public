using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class MasakGuidePdf
{
    private const string Publisher = "Mali Suçları Araştırma Kurulu Başkanlığı";
    private const int CoverPage = 1;
    private const int VersionTablePage = 2;
    private const int LastIdentityPage = 5;
    private static readonly Regex VersionRow = new(
        @"(?<![\d.])(?<version>\d+\.\d+)\s+(?<date>\d{2}\.\d{2}\.\d{4})(?!\d)",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    internal static int Verify(byte[] bytes, MasakGuide guide, CancellationToken token)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw MasakGuideSearchClient.Changed();

        try
        {
            using var pdf = PdfDocument.Open(bytes);
            if (pdf.NumberOfPages < VersionTablePage)
                throw MasakGuideSearchClient.Changed();

            var cover = Extract(pdf, CoverPage, token);
            var table = Extract(pdf, VersionTablePage, token);
            ValidateCoverAndVersion(cover, table, guide);

            var code = Compact(guide.DocumentNumber);
            for (var page = CoverPage; page <= Math.Min(pdf.NumberOfPages, LastIdentityPage); page++)
            {
                var text = page == CoverPage ? cover : page == VersionTablePage ? table : Extract(pdf, page, token);
                if (Compact(text).Contains(code, StringComparison.Ordinal))
                    return pdf.NumberOfPages;
            }
            throw MasakGuideSearchClient.Changed();
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw MasakGuideSearchClient.Changed();
        }
    }

    internal static void ValidateCoverAndVersion(string cover, string table, MasakGuide guide)
    {
        var coverText = Compact(cover);
        if (!coverText.Contains(Compact(Publisher), StringComparison.Ordinal) ||
            !coverText.Contains(Compact(MasakGuideCatalogue.GuideTitle), StringComparison.Ordinal) ||
            !coverText.Contains(Compact(guide.Sector), StringComparison.Ordinal) ||
            !Compact(table).Contains("surum tablosu", StringComparison.Ordinal))
            throw MasakGuideSearchClient.Changed();

        var rows = VersionRow.Matches(Compact(table)).Cast<Match>()
            .Select(match => (Version: match.Groups["version"].Value, Date: match.Groups["date"].Value)).ToArray();
        var expectedDate = guide.VersionDate.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        if (rows.Length == 0 || rows[^1] != (guide.Version, expectedDate) ||
            rows.Count(row => row.Version == guide.Version) != 1)
            throw MasakGuideSearchClient.Changed();
    }

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static string Compact(string value) => Whitespace().Replace(SearchText.FoldTurkish(value), " ").Trim();

    private static string Extract(PdfDocument pdf, int page, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return ContentOrderTextExtractor.GetText(pdf.GetPage(page));
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Whitespace();
}
