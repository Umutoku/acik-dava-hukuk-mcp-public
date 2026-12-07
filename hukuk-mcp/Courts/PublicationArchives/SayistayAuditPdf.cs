using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class SayistayAuditPdf
{
    private static readonly Regex Finding = new(
        @"^\s*bulgu\s+[0-9]{1,3}\s*[.:]\s*\S", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex Opinion = new(
        @"^\s*(?:[0-9]{1,2}[.)]\s*)?denetim gorusu\s*$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private const string ReportHeading = "denetim raporu";
    private const string YearSuffix = " yili";

    internal static AuditPdfEvidence Read(byte[] bytes, AuditReportLink report, int year, CancellationToken token)
    {
        var coverVerified = false;
        (string Title, int Page)? finding = null;
        int? opinionPage = null;
        bool partial;
        try
        {
            (_, partial) = DocumentText.Pdf(bytes, token, observePage: InspectPage);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw SayistayAuditSearchClient.Changed();
        }
        if (!coverVerified)
            throw SayistayAuditSearchClient.Changed();
        return new(Convert.ToHexStringLower(SHA256.HashData(bytes)), finding, opinionPage,
            partial || finding is null || opinionPage is null);

        void InspectPage(int page, string text)
        {
            if (page == 1)
            {
                var cover = SearchText.FoldTurkish(SayistayAuditPortal.Compact(text));
                var institution = SearchText.FoldTurkish(report.Institution);
                coverVerified = cover.Contains(institution, StringComparison.Ordinal) &&
                    cover.Contains(year.ToString(CultureInfo.InvariantCulture) + YearSuffix, StringComparison.Ordinal) &&
                    cover.Contains(ReportHeading, StringComparison.Ordinal);
                return;
            }
            if (!coverVerified || (finding is not null && opinionPage is not null))
                return;
            var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (lines.Take(5).Any(line => SearchText.FoldTurkish(line) is "icindekiler" or "bulgu listesi"))
                return;
            foreach (var line in lines)
            {
                var folded = SearchText.FoldTurkish(line);
                if (finding is null && line.Length <= 300 && !line.Contains("..", StringComparison.Ordinal) && Finding.IsMatch(folded))
                    finding = (line, page);
                if (opinionPage is null && Opinion.IsMatch(folded))
                    opinionPage = page;
            }
        }
    }
}

internal sealed record AuditPdfEvidence(string Sha256, (string Title, int Page)? Finding, int? OpinionPage, bool Partial);
