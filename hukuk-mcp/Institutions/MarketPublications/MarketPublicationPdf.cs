using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class MarketPublicationPdf
{
    internal static MarketTspbProof VerifyTspb(MarketPublicationKind kind, MarketPublicationRecord row, byte[] bytes,
        CancellationToken cancellation)
    {
        var header = ReadHeader(bytes, cancellation);
        if (header.Length == 0)
            return new(Hash(bytes), false);
        var label = kind == MarketPublicationKind.Circular ? CircularLabel() : LetterLabel();
        var number = label.Match(SearchText.FoldTurkish(header)).Groups["number"].Value;
        var dateText = TspbDate().Match(header).Groups["date"].Value;
        if (number != row.Number || !MarketPublicationDirectoryReader.TryTurkishDate(dateText, out var date) || date != row.Date)
            throw MarketPublicationSearchClient.Unverified();
        return new(Hash(bytes), true);
    }

    internal static MarketSpkProof VerifySpk(string? expectedNumber, Uri address, byte[] bytes, CancellationToken cancellation)
    {
        var header = SearchText.FoldTurkish(ReadHeader(bytes, cancellation));
        var identity = SpkTitle(header);
        if (identity is null || expectedNumber is not null && expectedNumber != identity.Number)
            throw MarketPublicationSearchClient.Unverified();
        var title = "SPK İlke Kararı " + identity.Number;
        return new(new(identity.Number, identity.Date, title, address), identity.BoardNumber,
            SpkBulletin().Match(header).Groups["bulletin"].Value, Hash(bytes), identity.Form);
    }

    internal static MarketSpkIdentity? SpkTitle(string title)
    {
        var folded = SearchText.FoldTurkish(title);
        var identity = SpkIdentity().Match(folded);
        if (!identity.Success || !RegulatorPublicationMarkup.TryDay(identity.Groups["day"].Value, out var day))
            return null;
        var decision = MarketPublicationQuery.FormatPrincipleCode(identity.Groups["number"].Value);
        var board = identity.Groups["board"].Value.Replace('-', '/');
        var afterTitle = folded.AsSpan(identity.Index + identity.Length).TrimStart();
        return new(decision, day, board, afterTitle.StartsWith("na iliskin duyuru", StringComparison.Ordinal)
            ? "principle-notice" : "principle-text");
    }

    private static string ReadHeader(byte[] bytes, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw MarketPublicationSearchClient.Unverified();
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            var extracted = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
            cancellation.ThrowIfCancellationRequested();
            return RegulatorPublicationMarkup.Compact(extracted[..Math.Min(extracted.Length, 3600)]);
        }
        catch (Exception failure) when (failure is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw MarketPublicationSearchClient.Unverified();
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    [GeneratedRegex(@"\bgenel\s*ge\s*(?:no\s*[:.]?\s*)?(?<number>[1-9][0-9]{0,6})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CircularLabel();

    [GeneratedRegex(@"\bgenel\s*mektup\s*(?:no\s*[:.]?\s*)?(?<number>[1-9][0-9]{0,6})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex LetterLabel();

    [GeneratedRegex(@"(?:İstanbul|Istanbul)\s*[,;:]?\s*(?<date>[0-9]{1,2}\s+\p{L}+\s+[0-9]{4})",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex TspbDate();

    [GeneratedRegex(@"\bkurul\s+karar\s+organi(?:['’‘]?(?:nin|nun))?\s+i\s*-\s*spk(?:\.|\s)+(?<number>[0-9]{1,4}(?:\.[0-9]{1,4}){1,3}(?:\.[a-z])?)\s*\(\s*(?<day>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\s+tarih(?:li)?\s+ve\s+(?<board>[0-9]{1,4}[/\-][0-9]{1,6})\s*(?:s\.?\s*k\.?|sayili)\s*\)\s*(?:sayili\s+)?ilke\s+karari",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SpkIdentity();

    [GeneratedRegex(@"(?<bulletin>[0-9]{4}/[0-9]{1,4})\s+sayili\s+spk\s+haftalik\s+bulteni",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SpkBulletin();
}

internal sealed record MarketSpkIdentity(string Number, DateOnly Date, string BoardNumber, string Form);
internal sealed record MarketTspbProof(string Sha256, bool HeaderVerified);
internal sealed record MarketSpkProof(
    MarketPublicationRecord Record, string BoardNumber, string BulletinNumber, string Sha256, string Form);
