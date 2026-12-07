using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class RegulatorDecisionDocument
{
    internal const string PdfMediaType = "application/pdf";
    internal const string WordMediaType = "regulator-decision-docx";

    internal static RegulatorDocumentVerification Verify(string source, RegulatorDecisionRow row, byte[] bytes,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();

        string header;
        try
        {
            var text = ReadHeader(row.MediaType, bytes, cancellation);
            header = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(text[..Math.Min(5000, text.Length)]));
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw Unverified();
        }
        if (source == RegulatorDecisionSearchClient.Epdk && row.MediaType == PdfMediaType && header.Length == 0)
            return new(Convert.ToHexStringLower(SHA256.HashData(bytes)), false);

        var publisher = source switch
        {
            RegulatorDecisionSearchClient.Btk => "bilgi teknolojileri ve iletisim kurulu",
            RegulatorDecisionSearchClient.Bddk => "bankacilik duzenleme ve denetleme kurulu",
            RegulatorDecisionSearchClient.Epdk => "enerji piyasasi duzenleme kurulu",
            _ => throw Unverified()
        };
        var number = Number().Match(header).Groups["number"].Value;
        var decisionDay = Day().Match(header);
        var date = source == RegulatorDecisionSearchClient.Epdk && !decisionDay.Success
            ? MeetingDay().Match(header).Groups["date"].Value : decisionDay.Groups["date"].Value;
        if (!header.Contains(publisher, StringComparison.Ordinal) ||
            number != SearchText.FoldTurkish(row.Number) ||
            !RegulatorPublicationMarkup.TryDay(date, out var day) || day != row.Date)
            throw Unverified();

        return new(Convert.ToHexStringLower(SHA256.HashData(bytes)), true);
    }

    private static string ReadHeader(string? media, byte[] bytes, CancellationToken cancellation)
    {
        if (media == WordMediaType && bytes.AsSpan().StartsWith("PK\x03\x04"u8))
            return LocalDocumentText.Read("official.docx", bytes, cancellation).Text;
        if (media != PdfMediaType || !bytes.AsSpan().StartsWith("%PDF-"u8))
            throw Unverified();
        using var pdf = PdfDocument.Open(bytes);
        return ContentOrderTextExtractor.GetText(pdf.GetPage(1));
    }

    private static ResearchFailure Unverified() =>
        new("identity-unverified", ResearchMessages.Get(ResearchMessages.RegulatorDocumentUnverified));

    [GeneratedRegex(@"\bkarar\s+(?:sayisi|(?:sira\s+)?no(?:su)?\.?)\s*[:\-–]?\s*(?<number>[0-9]{4}/[a-z0-9]{1,3}-[a-z0-9]{1,8}/[0-9]{1,6}|[0-9]{1,8}(?:[-/][0-9]{1,3})?)\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Number();

    [GeneratedRegex(@"\bkarar\s+tarihi\s*[:\-–]?\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Day();

    [GeneratedRegex(@"\btoplanti\s+tarihi\s*[:\-–]?\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex MeetingDay();
}

internal sealed record RegulatorDocumentVerification(string Sha256, bool HeaderVerified);
