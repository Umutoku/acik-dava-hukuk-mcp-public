using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static class PaymentLegislationEvidence
{
    private const string Issuer = "turkiye cumhuriyet merkez bankasindan:";
    private const int GazetteHeadingLength = 1800;
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static void Verify(PaymentLegislationItem item, byte[] bytes, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            if (item.IsLaw)
            {
                if (!bytes.AsSpan().StartsWith("%PDF-"u8))
                    throw Changed();
                using var pdf = PdfDocument.Open(bytes);
                ValidateLawHeader(item, ContentOrderTextExtractor.GetText(pdf.GetPage(1)));
                return;
            }

            var normalized = Compact(DocumentText.Html(DecodeGazette(bytes), token));
            ValidateGazette(item, normalized);
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    internal static void ValidateLawHeader(PaymentLegislationItem item, string text)
    {
        var heading = Compact(text);
        var publication = item.PublishedOn.ToString("d/M/yyyy", CultureInfo.InvariantCulture);
        var issue = item.Issue.ToString(CultureInfo.InvariantCulture);
        if (!heading.StartsWith(Compact(item.Title) + " ", StringComparison.Ordinal) ||
            !Matches(heading, $@"\bkanun numarasi\s*:\s*{PaymentLegislationCatalog.LawNumber}\b") ||
            !Matches(heading, $@"\byayimlandigi resmi gazete\s*:\s*tarih\s*:\s*{publication}\s+sayi\s*:\s*{issue}\b"))
            throw Changed();
    }

    private static void ValidateGazette(PaymentLegislationItem item, string text)
    {
        var heading = text[..Math.Min(text.Length, GazetteHeadingLength)];
        var publication = Compact(item.PublishedOn.ToString("d MMMM yyyy", Turkish));
        var issue = item.Issue.ToString(CultureInfo.InvariantCulture);
        var issuer = heading.IndexOf(Issuer, StringComparison.Ordinal);
        if (issuer < 0 || !Matches(heading[..issuer], $@"\A{publication}\s+\p{{L}}+\s+resmi gazete\s+sayi\s*:\s*{issue}\b") ||
            !heading[(issuer + Issuer.Length)..].TrimStart().StartsWith(Compact(item.Title) + " ", StringComparison.Ordinal) ||
            !Matches(heading[issuer..], @"\bmadde\s+1\s*[-–—]"))
            throw Changed();

        if (item.AmendsIssue is { } originalIssue)
        {
            if (!Matches(heading[issuer..], $@"\b1/12/2021 tarihli ve {originalIssue} sayili resmi gazete"))
                throw Changed();
        }
        else if (!Matches(heading[issuer..], $@"\b{PaymentLegislationCatalog.LawNumber} sayili odeme ve menkul kiymet"))
        {
            throw Changed();
        }
    }

    private static bool Matches(string value, string pattern) =>
        Regex.IsMatch(value, pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));

    private static string Compact(string text) =>
        string.Join(' ', SearchText.FoldTurkish(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static byte[] DecodeGazette(byte[] bytes)
    {
        try
        {
            _ = StrictUtf8.GetCharCount(bytes);
            return bytes;
        }
        catch (DecoderFallbackException)
        {
            return Encoding.UTF8.GetBytes(CodePagesEncodingProvider.Instance.GetEncoding(1254)!.GetString(bytes));
        }
    }

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.PaymentLegislationResponse));
}
