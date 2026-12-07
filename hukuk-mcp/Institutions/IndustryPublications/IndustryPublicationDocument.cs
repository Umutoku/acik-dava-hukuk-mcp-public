using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed record IndustryPublicationVerification(string Sha256, DateOnly? Date, bool HeaderVerified);

internal static partial class IndustryPublicationDocument
{
    internal static IndustryPublicationVerification Verify(IndustryPublicationKind kind, IndustryPublicationRow row,
        byte[] bytes, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw IndustryPublicationSearchClient.Unverified();

        var header = ReadHeader(bytes, kind == IndustryPublicationKind.Bulletin, cancellation);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (header.Length == 0)
            return new(sha256, row.Date, false);

        if (kind == IndustryPublicationKind.Bulletin)
            return VerifyBulletin(row, header, sha256);
        var identity = kind switch
        {
            IndustryPublicationKind.SeddkDecision => DecisionIdentity().Match(header),
            IndustryPublicationKind.SeddkCircular => CircularIdentity().Match(header),
            _ => throw IndustryPublicationSearchClient.Unverified()
        };
        if (!identity.Success)
            return new(sha256, row.Date, false);
        if (!IndustryPublicationDate.TryRead(identity.Groups["date"].Value, out var date) ||
            (row.Date is { } listed && listed != date) || identity.Groups["number"].Value != row.Number)
            throw IndustryPublicationSearchClient.Unverified();

        return new(sha256, date, true);
    }

    private static IndustryPublicationVerification VerifyBulletin(IndustryPublicationRow row, string header, string sha256)
    {
        var issue = BulletinIssue().Match(header);
        var day = BulletinDate().Match(header);
        if (!issue.Success || !day.Success || !header.Contains("turk patent ve marka kurumu", StringComparison.Ordinal) ||
            !header.Contains("cografi isaret ve geleneksel urun adi bulteni", StringComparison.Ordinal))
            return new(sha256, row.Date, false);
        if (!IndustryPublicationDate.TryRead(day.Groups["date"].Value, out var date) || date != row.Date ||
            issue.Groups["number"].Value != row.Number)
            throw IndustryPublicationSearchClient.Unverified();
        return new(sha256, date, true);
    }

    private static string ReadHeader(byte[] bytes, bool includeInsideCover, CancellationToken cancellation)
    {
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            var first = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
            cancellation.ThrowIfCancellationRequested();
            if (!includeInsideCover || pdf.NumberOfPages < 2)
                return Normalize(first, 2300);
            var inside = ContentOrderTextExtractor.GetText(pdf.GetPage(2));
            return Normalize(first, 1400) + " " + Normalize(inside, 1400);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw IndustryPublicationSearchClient.Unverified();
        }
    }

    private static string Normalize(string text, int max) => SearchText.FoldTurkish(
        RegulatorPublicationMarkup.Compact(text[..Math.Min(text.Length, max)]));

    [GeneratedRegex(@"sigortacilik ve ozel emeklilik duzenleme ve denetleme kurulu.{0,20}?\s+(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\s+tarih\w*\s+ve\s+(?<number>[1-9][0-9]{0,6})\s+sayili\s+karar",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionIdentity();

    [GeneratedRegex(@"sigortacilik ve ozel emeklilik duzenleme ve denetleme kurumundan\s*[:;]\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\s+.{3,170}?\bgenelge\s*\((?<number>[12][0-9]{3}/[1-9][0-9]{0,5})\)",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CircularIdentity();

    [GeneratedRegex(@"[12][0-9]{3}/(?<number>[1-9][0-9]{0,6})\s+sayili\s+resmi\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BulletinIssue();

    [GeneratedRegex(@"\byayim\s+tarihi\s*:\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BulletinDate();
}
