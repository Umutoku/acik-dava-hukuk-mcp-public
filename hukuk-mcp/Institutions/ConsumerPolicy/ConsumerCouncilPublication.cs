using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed partial record ConsumerCouncilPublication(DateOnly MeetingDate, string DocumentType, string Sha256)
{
    private const int MaximumHeaderCharacters = 600;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static ConsumerCouncilPublication Read(ConsumerCouncilMeeting expected, byte[] bytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            var text = expected.Format == ConsumerCouncilIndex.Pdf ? ReadFirstPage(bytes) :
                LocalDocumentText.Read(expected.Address.AbsolutePath, bytes, token).Text;
            var header = Header().Match(Whitespace().Replace(text[..Math.Min(text.Length, MaximumHeaderCharacters)], " ").Trim());
            if (!header.Success || header.Groups["number"].Value != expected.Number ||
                header.Groups["year"].Value != expected.Year ||
                !DateOnly.TryParseExact(header.Groups["date"].Value, ["d MMMM yyyy", "d.M.yyyy", "d/MM/yyyy"],
                    Turkish, DateTimeStyles.AllowWhiteSpaces, out var date))
                throw ConsumerCouncilClient.Changed();

            var kind = SearchText.FoldTurkish(header.Groups["type"].Value).StartsWith("tutanak", StringComparison.Ordinal)
                ? "consumer-council-minutes" : "consumer-council-recommendations";
            return new(date, kind, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException or ResearchFailure))
        {
            throw ConsumerCouncilClient.Changed();
        }
    }

    private static string ReadFirstPage(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw ConsumerCouncilClient.Changed();
        using var pdf = PdfDocument.Open(bytes);
        return ContentOrderTextExtractor.GetText(pdf.GetPage(1));
    }

    [GeneratedRegex(@"\A(?<number>[1-9][0-9]{0,2})\s*\.\s*t[uü]ket[iİı]c[iİı]\s+konsey[iİı]\s+(?<type>kararlar[ıiİ]|tutanak(?:lar[ıiİ])?)\s*[:\-–]?\s*\(?(?<date>[0-9]{1,2}(?:\s+\p{L}+\s+|[./][0-9]{1,2}[./])(?<year>[1-9][0-9]{3}))\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex Header();

    [GeneratedRegex(@"[\s\u200b]+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Whitespace();
}
