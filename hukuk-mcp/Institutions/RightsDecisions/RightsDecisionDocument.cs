using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class RightsDecisionDocument
{
    private const int MaximumExcerpt = 720;
    private const int HeaderLength = 6000;

    internal static bool RequiresVerification(byte[] bytes)
    {
        if (!Encoding.UTF8.GetString(bytes.AsSpan(0, Math.Min(bytes.Length, 128))).TrimStart('\uFEFF', ' ', '\r', '\n', '\t')
                .StartsWith('<'))
            return false;
        using var page = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        return page.QuerySelector("input[type=password], .g-recaptcha, #challenge-form, iframe[src*='recaptcha'], .cf-turnstile") is not null;
    }

    internal static RightsDecisionProof Verify(string source, RightsDecisionRow row, byte[] bytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (source == RightsDecisionSearchClient.Tbb)
            return new(row.Date ?? throw RightsDecisionSearchClient.Changed(), Hash(bytes),
                Excerpt(RightsBarDecisions.Verify(row, bytes, token)));

        var text = PdfHeader(bytes);
        var date = VerifyPdfHeader(source, row, text);
        var bodyStart = NumberedSection().Match(text);
        var excerpt = bodyStart.Success ? Excerpt(text[(bodyStart.Index + bodyStart.Length)..]) : "";
        return new(date, Hash(bytes), excerpt);
    }

    internal static (DateOnly Date, string Hash) VerifyTihekPdfIdentity(RightsDecisionRow row, byte[] bytes)
    {
        var date = VerifyPdfHeader(RightsDecisionSearchClient.Tihek, row, PdfHeader(bytes));
        return (date, Hash(bytes));
    }

    internal static DateOnly VerifyPdfHeader(string source, RightsDecisionRow row, string content)
    {
        var text = SearchText.FoldTurkish(content);
        var isKdk = source == RightsDecisionSearchClient.Kdk;
        if (!isKdk && NumberedSection().Match(text) is { Success: true } section)
            text = text[..section.Index];
        var publisher = isKdk ? RightsDecisionSearchClient.KdkPublisher : RightsDecisionSearchClient.TihekPublisher;
        if (!text.Contains(SearchText.FoldTurkish(publisher), StringComparison.Ordinal))
            throw RightsDecisionSearchClient.Changed();

        var day = isKdk ? KdkDate(row, text) : TihekDate(row, text);
        if (row.Date is { } expected && day != expected)
            throw RightsDecisionSearchClient.Changed();
        return day;
    }

    private static DateOnly KdkDate(RightsDecisionRow row, string text)
    {
        var application = KdkApplication().Match(text).Groups["number"].Value;
        var number = KdkNumber().Match(text).Groups["number"].Value;
        var detached = KdkDetached().Match(text);
        var labeledDate = KdkLabeledDate().Match(text).Groups["date"].Value;
        var decisionType = SearchText.FoldTurkish(row.DecisionType);
        if (application != row.LookupNumber || decisionType.Length == 0 ||
            !RegulatorPublicationMarkup.Compact(text).Contains(decisionType, StringComparison.Ordinal) ||
            (number.Length > 0 ? number : detached.Groups["number"].Value) != row.DecisionNumber ||
            !RegulatorPublicationMarkup.TryDay(labeledDate.Length > 0 ? labeledDate : detached.Groups["date"].Value, out var date))
            throw RightsDecisionSearchClient.Changed();
        return date;
    }

    private static DateOnly TihekDate(RightsDecisionRow row, string text)
    {
        var numbers = TihekNumber().Matches(text).Select(match => match.Groups["number"].Value)
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        var days = TihekMeetingDate().Matches(text)
            .Select(match => RegulatorPublicationMarkup.TryDay(match.Groups["date"].Value, out var day) ? day : (DateOnly?)null)
            .Distinct().Take(2).ToArray();
        if (numbers is not [var uniqueNumber] || uniqueNumber != row.DecisionNumber || days is not [{ } uniqueDate])
            throw RightsDecisionSearchClient.Changed();
        return uniqueDate;
    }

    private static string PdfHeader(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw RightsDecisionSearchClient.Changed();
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            var page = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
            return page[..Math.Min(page.Length, HeaderLength)];
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw RightsDecisionSearchClient.Changed();
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static string Excerpt(string value)
    {
        var text = DocumentText.Clean(value);
        return text.Length <= MaximumExcerpt ? text : text[..MaximumExcerpt].TrimEnd();
    }

    [GeneratedRegex(@"\bbasvuru\s+no(?:su)?\s*:\s*(?<number>[0-9]{4}/[1-9][0-9]{0,9})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex KdkApplication();

    [GeneratedRegex(@"\b(?:karar\s+no(?:su)?|sayi)\s*:[^\r\n]*?\b(?:e\.)?(?<number>[1-9][0-9]{0,9})[ \t]*\r?$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex KdkNumber();

    [GeneratedRegex(@"\bkarar\s+tarihi\s*:\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex KdkLabeledDate();

    [GeneratedRegex(@"(?m)^[ \t]*e\.(?<number>[1-9][0-9]{0,9})[ \t]*\r?\n[ \t]*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex KdkDetached();

    [GeneratedRegex(@"\bkarar\s+(?:numarasi|no(?:su)?)\s*:\s*(?<number>[0-9]{4}/[1-9][0-9]{0,9})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TihekNumber();

    [GeneratedRegex(@"\btoplanti\s+tarihi(?:\s*/\s*sayisi)?\s*:\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TihekMeetingDate();

    [GeneratedRegex(@"(?im)^[ \t]*I[.][ \t]+[^\r\n]{1,120}\r?\n",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NumberedSection();
}
