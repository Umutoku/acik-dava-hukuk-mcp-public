using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static class StatutePdfEvidence
{
    internal static SearchPage Read(byte[] bytes, string address, string number, string? article,
        string? contentQuery, TimeProvider clock, CancellationToken token)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
        {
            throw Changed();
        }

        token.ThrowIfCancellationRequested();
        string heading;
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            heading = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            throw Changed();
        }

        var numberLine = Regex.Match(heading, @"(?im)^\s*Kanun\s+Numarası\s*:\s*(?<number>[0-9]{1,6})\b");
        if (!numberLine.Success || numberLine.Groups["number"].Value != number)
        {
            throw new ResearchFailure("identity-unverified", "PDF başlığında istenen kanun numarası doğrulanamadı.");
        }

        var title = heading[..numberLine.Index].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault(line => line.Any(char.IsLetter));
        var document = new SearchDocument(
            "kanun:" + number, "kanun", title is { Length: <= 200 } ? title : number + " sayılı kanun",
            address, "", number, "", "", clock.GetUtcNow(), Convert.ToHexStringLower(SHA256.HashData(bytes)))
        {
            LegislationType = "kanun"
        };
        if (article is null && contentQuery is null)
        {
            return new SearchPage([document], 1, 1, SearchScope: "official-pdf-number");
        }

        (string body, bool partial) extraction;
        try
        {
            extraction = DocumentText.Pdf(bytes, token, addPageMarkers: true);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw new ResearchFailure("article-index-unverified", "Mevzuat PDF’inde madde dizini çıkarılamadı.");
        }

        var (body, partial) = extraction;
        if (contentQuery is not null)
        {
            var locations = StatuteArticleExtractor.FindContaining(body, contentQuery, partial);
            var documents = locations.Select(location => document with
            {
                Id = $"{document.Id}:{location.Address}",
                Details = new Dictionary<string, string>
                {
                    ["article"] = location.Address,
                    ["startPage"] = location.StartPage.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["endPage"] = location.EndPage.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["articleSha256"] = location.TextSha256
                }
            }).ToArray();
            return new SearchPage(documents, documents.Length, Math.Max(documents.Length, 1), SearchScope: "official-pdf-content-location");
        }
        var match = StatuteArticleExtractor.Find(body, article!, partial);
        return new SearchPage(match is null ? [] : [document], match is null ? 0 : 1, 1, match, "official-pdf-article");
    }

    private static ResearchFailure Changed() => new("source-changed", "Resmî kaynak beklenen belge veya künye biçimini döndürmedi.");
}
