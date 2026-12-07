using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class DirectProcurementPdfEvidence
{
    private const int FirstPageTextLimit = 48 * 1024;
    private const int MaximumCodes = 128;
    private const string PublishedNotice = "dogrudan temin duyurusu yayimlanmis";
    private const string DateAndTimeFormat = "dd.MM.yyyy HH:mm";

    internal static DirectProcurementPdfMetadata Read(byte[] bytes, string expectedDtn)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw Changed();

        try
        {
            using var pdf = PdfDocument.Open(bytes);
            return ReadFirstPage(ContentOrderTextExtractor.GetText(pdf.GetPage(1)), expectedDtn);
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    internal static DirectProcurementPdfMetadata ReadFirstPage(string text, string expectedDtn)
    {
        if (text.Length is 0 or > FirstPageTextLimit || !MebDirectProcurementClient.IsRegistration(expectedDtn))
            throw Changed();

        var folded = SearchText.FoldTurkish(DocumentText.Clean(text));
        return ResultHeading().IsMatch(folded) ? ReadResult(folded, expectedDtn) : ReadAnnouncement(folded, expectedDtn);
    }

    private static DirectProcurementPdfMetadata ReadAnnouncement(string folded, string expectedDtn)
    {
        var registration = UniqueMarker(Registration(), folded);
        var codes = UniqueMarker(Codes(), folded);
        var deadline = UniqueMarker(Deadline(), folded);
        var status = UniqueMarker(Status(), folded);
        if (!registration.Groups["dtn"].Value.Equals(expectedDtn, StringComparison.OrdinalIgnoreCase) ||
            registration.Index >= codes.Index || codes.Index >= deadline.Index || deadline.Index >= status.Index)
            throw Changed();

        var codeValues = folded[(codes.Index + codes.Length)..deadline.Index].Trim().Split(',');
        if (codeValues.Length is 0 or > MaximumCodes)
            throw Changed();
        var verifiedCodes = codeValues.Select(RemoveCodeSpacing).ToArray();
        if (verifiedCodes.Any(code => code.Length is < 8 or > 10 || !code.All(char.IsAsciiDigit)) ||
            verifiedCodes.Distinct(StringComparer.Ordinal).Count() != verifiedCodes.Length)
            throw Changed();

        return new(expectedDtn.ToUpperInvariant(), MebDirectProcurementClient.Announcement,
            verifiedCodes, ReadDate(deadline), null);
    }

    private static DirectProcurementPdfMetadata ReadResult(string folded, string expectedDtn)
    {
        var heading = UniqueMarker(ResultHeading(), folded);
        var registration = UniqueMarker(ResultRegistration(), folded);
        var start = UniqueMarker(ProcurementSection(), folded);
        var end = UniqueMarker(ContractSection(), folded);
        if (!registration.Groups["dtn"].Value.Equals(expectedDtn, StringComparison.OrdinalIgnoreCase) ||
            heading.Index >= registration.Index || registration.Index >= start.Index || start.Index >= end.Index ||
            Registration().IsMatch(folded))
            throw Changed();

        var date = UniqueMarker(ProcurementDate(), folded[(start.Index + start.Length)..end.Index]);
        return new(expectedDtn.ToUpperInvariant(), MebDirectProcurementClient.ResultAnnouncement,
            null, null, ReadDate(date));
    }

    private static DateTime ReadDate(Match field)
    {
        var value = field.Groups["date"].Value + " " + field.Groups["time"].Value;
        return DateTime.TryParseExact(value, DateAndTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw Changed();
    }

    private static string RemoveCodeSpacing(string value) =>
        string.Concat(value.Where(character => !char.IsWhiteSpace(character)));

    private static Match UniqueMarker(Regex pattern, string text)
    {
        var matches = pattern.Matches(text).Take(2).ToArray();
        return matches is [var result] ? result : throw Changed();
    }

    private static ResearchFailure Changed() =>
        new("identity-unverified", ResearchMessages.Get(ResearchMessages.DirectProcurementPdfIdentity));

    [GeneratedRegex(@"^dogrudan temin numarasi[ \t]*:?[\s]*(?<dtn>[0-9]{2}dt[1-9][0-9]{0,8})[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Registration();

    [GeneratedRegex(@"^brans kod[li]ari[ \t]*\(okas\)[ \t]*:?[ \t]*",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Codes();

    [GeneratedRegex(@"^tekliflerin verilecegi son tarih\s+ve saat[ \t]*:?\s*(?<date>[0-9]{2}\.[0-9]{2}\.[0-9]{4})[ \t]*(?<time>[0-9]{2}:[0-9]{2})[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Deadline();

    [GeneratedRegex(@"^dogrudan temin durumu[ \t]*:?\s*" + PublishedNotice + @"[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Status();

    [GeneratedRegex(@"^dogrudan temin sonuc duyurusu[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ResultHeading();

    // Some official legacy PDF fonts map the i glyphs in these fixed labels to NUL.
    // DTN and date captures continue to require literal ASCII digits.
    [GeneratedRegex(@"^dogrudan (?:temin|tem\x00n) kayit\s+numarasi[ \t]*:[ \t]*(?<dtn>[0-9]{2}dt[1-9][0-9]{0,8})[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ResultRegistration();

    [GeneratedRegex(@"^1[ \t]*-[ \t]*dogrudan (?:teminin|tem\x00n\x00n)[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ProcurementSection();

    [GeneratedRegex(@"^2[ \t]*-[ \t]*(?:sozlesmenin|sozlesmen\x00n)/alimin[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ContractSection();

    [GeneratedRegex(@"^a\)[ \t]*(?:tarihi|tar\x00h\x00)[ \t]*:[ \t]*(?<date>[0-9]{2}\.[0-9]{2}\.[0-9]{4})[ \t]+(?<time>[0-9]{2}:[0-9]{2})[ \t]*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ProcurementDate();
}

internal sealed record DirectProcurementPdfMetadata(string Dtn, string NoticeType, string[]? OkasCodes,
    DateTime? SubmissionDeadlineLocal, DateTime? ProcurementDateLocal);
