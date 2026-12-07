using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using static AcikDava.HukukMcp.BoardBroadcastDecisionIndex;
using static AcikDava.HukukMcp.BoardDecisionRoutes;

namespace AcikDava.HukukMcp;

internal sealed partial record BoardDecisionEvidence(string Sha256, string Number = "", string Date = "", string Meeting = "",
    string Excerpt = "", string? Limitation = null, bool DocumentVerified = true, string? Year = null)
{
    internal const string NoText = "first-page-no-text";
    internal const string Redacted = "publisher-anonymized";
    internal const string RedactedDate = "publisher-date-redacted";
    internal const string NoCitation = "publisher-citation-absent";
    internal const string Pdf = "application/pdf";
    private const int ExcerptLimit = 1600;

    internal static BoardDecisionEvidence Read(string series, BoardDecisionEntry entry, byte[] bytes, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        try
        {
            if (series is RtukDecision or RtukPrinciple)
                return ReadBroadcast(series, entry, bytes, hash, cancellation);
            if (!bytes.AsSpan().StartsWith("%PDF-"u8))
                throw BoardDecisionSearchClient.Unverified();
            using var pdf = PdfDocument.Open(bytes);
            var text = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
            var header = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(text[..Math.Min(text.Length, 1900)]));
            if (header.Length == 0)
                return new(hash, Limitation: NoText, DocumentVerified: false);
            return series is HskEthics or HskDiscipline ? ReadJudicial(series, header, text, hash) : ReadEthics(entry, header, hash);
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw BoardDecisionSearchClient.Unverified();
        }
    }

    private static BoardDecisionEvidence ReadJudicial(string series, string header, string text, string hash)
    {
        var expected = series == HskDiscipline ? "ikinci daire karari" : "genel kurul";
        if (!JudicialHeading().IsMatch(header) ||
            !header.Contains(expected, StringComparison.Ordinal) || !AnonymizedIdentity().IsMatch(header))
            throw BoardDecisionSearchClient.Unverified();

        return new(hash, Excerpt: ExcerptOf(text), Limitation: Redacted);
    }

    private static BoardDecisionEvidence ReadEthics(BoardDecisionEntry entry, string header, string hash)
    {
        var number = EthicsDocumentNumber().Match(header).Groups["number"].Value;
        if (!header.Contains("kamu gorevlileri etik kurulu", StringComparison.Ordinal) || number != entry.Number)
            throw BoardDecisionSearchClient.Unverified();
        var date = IsoDate(EthicsDocumentDay().Match(header).Groups["date"].Value);
        if (entry.Date.Length > 0 && date.Length > 0 && entry.Date != date)
            throw BoardDecisionSearchClient.Unverified();
        var redaction = EthicsRedactedDay().Match(header);
        var year = redaction.Groups["year"].Value;
        var limitation = date.Length > 0 ? null : redaction.Success ? RedactedDate : NoCitation;
        return new(hash, number, date, Limitation: limitation,
            Year: year.Length == 0 ? null : year);
    }

    private static BoardDecisionEvidence ReadBroadcast(string series, BoardDecisionEntry entry, byte[] bytes, string hash,
        CancellationToken cancellation)
    {
        using var document = RegulatorPublicationMarkup.Parse(bytes);
        var panel = document.QuerySelector("article section.upcoming-events-block > div") ?? throw BoardDecisionSearchClient.Unverified();
        var body = panel.QuerySelector("#content") ?? throw BoardDecisionSearchClient.Unverified();
        var text = DocumentText.Html(Encoding.UTF8.GetBytes(body.InnerHtml), cancellation);
        if (text.Length == 0)
            throw BoardDecisionSearchClient.Unverified();
        if (series == RtukDecision)
        {
            var meeting = Field(panel.Children, MeetingField);
            var number = Field(panel.Children, NumberField);
            var date = IsoDate(Field(panel.Children, DateField));
            if (entry.Meeting != meeting || entry.Number != number || entry.Date != date)
                throw BoardDecisionSearchClient.Unverified();
            return new(hash, number, date, meeting, ExcerptOf(text));
        }

        if (SearchText.FoldTurkish(Flat(panel.QuerySelector("h5"))) != SearchText.FoldTurkish(entry.Title))
            throw BoardDecisionSearchClient.Unverified();
        var header = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(text[..Math.Min(text.Length, 1100)]));
        var match = PrincipleCitation().Match(header);
        return match.Success
            ? new(hash, match.Groups["number"].Value, IsoDate(match.Groups["date"].Value), match.Groups["meeting"].Value, ExcerptOf(text))
            : new(hash, Excerpt: ExcerptOf(text), Limitation: NoCitation);
    }

    private static string ExcerptOf(string text)
    {
        var compact = RegulatorPublicationMarkup.Compact(text);
        if (compact.Length <= ExcerptLimit)
            return compact;
        return compact[..(char.IsHighSurrogate(compact[ExcerptLimit - 1]) ? ExcerptLimit - 1 : ExcerptLimit)] + "…";
    }

    [GeneratedRegex(@"\bkarar\s+(?:no|numarasi)\s*:?\s*[.…]{1,8}(?:\s|$)",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex AnonymizedIdentity();

    [GeneratedRegex(@"\A(?:[0-9]{1,3}\s+)?hakimler\s+ve\s+savcilar\s+(?:yuksek\s+)?kurulu\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex JudicialHeading();

    [GeneratedRegex(@"\bkarar\s+(?:no|numarasi|sayisi)\s*:?\s*(?<number>[0-9]{4}/[0-9]{1,8})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EthicsDocumentNumber();

    [GeneratedRegex(@"\bkarar\s+tarihi\s*:?\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EthicsDocumentDay();

    [GeneratedRegex(@"\bkarar\s+tarihi\s*:?\s*[.…]{1,5}/[.…]{1,5}/(?<year>[0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EthicsRedactedDay();

    [GeneratedRegex(@"\b(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\s+tarih\s+ve\s+(?<meeting>[0-9]{4}/[0-9]{1,4})\s+sayili\s+toplantida\s+alinan\s+(?<number>[1-9][0-9]{0,3})\s+no[’' ]*lu\s+karar\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PrincipleCitation();
}
