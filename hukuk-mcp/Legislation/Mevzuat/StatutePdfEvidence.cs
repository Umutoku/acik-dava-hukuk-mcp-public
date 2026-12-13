using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static class StatutePdfEvidence
{
    private static readonly Regex IdentityLine = new(
        @"^[^\S\r\n]*Kanun(?:un)?[^\S\r\n]+Numaras[ıi][^\S\r\n]*:[^\S\r\n]*(?<number>[1-9][0-9]{0,5})[^\S\r\n]*\r?$",
        RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));

    internal static int VerifyIdentity(string firstPage, string expectedNumber)
    {
        var lines = IdentityLine.Matches(firstPage);
        if (lines.Count != 1 || lines[0].Index > 1500 || lines[0].Groups["number"].Value != expectedNumber)
            throw new ResearchFailure("identity-unverified", "PDF başlığında istenen kanun numarası doğrulanamadı.");
        return lines[0].Index;
    }

    internal static SearchPage Read(byte[] bytes, string address, string number, string? article,
        string? contentQuery, TimeProvider clock, CancellationToken token, bool topic = false)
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

        var titleEnd = VerifyIdentity(heading, number);
        var title = heading[..titleEnd].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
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
            extraction = DocumentText.StatuteIndex(bytes, token);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw new ResearchFailure("article-index-unverified", "Mevzuat PDF’inde madde dizini çıkarılamadı.");
        }

        var (body, partial) = extraction;
        if (contentQuery is not null)
        {
            var locations = StatuteArticleExtractor.FindContaining(body, contentQuery, partial, topic, token);
            var documents = locations.Select(location => document with
            {
                Id = $"{document.Id}:{location.Address}",
                Details = new Dictionary<string, string>
                {
                    ["article"] = location.Address,
                    ["matchField"] = (topic ? "topic-" : "") + (location.CaptionMatch ? "caption" : "body"),
                    ["startPage"] = location.StartPage.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["endPage"] = location.EndPage.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["articleSha256"] = location.TextSha256
                }
            }).ToArray();
            return new SearchPage(documents, documents.Length, Math.Max(documents.Length, 1),
                SearchScope: topic ? "official-pdf-topic-candidates" : "official-pdf-content-location");
        }
        var match = StatuteArticleExtractor.Find(body, article!, partial);
        return new SearchPage(match is null ? [] : [document], match is null ? 0 : 1, 1, match, "official-pdf-article");
    }

    private static ResearchFailure Changed() => new("source-changed", "Resmî kaynak beklenen belge veya künye biçimini döndürmedi.");
}
