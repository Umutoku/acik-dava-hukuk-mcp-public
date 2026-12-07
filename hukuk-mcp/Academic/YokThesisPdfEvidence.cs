using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static class YokThesisPdfEvidence
{
    private const string CardRoute = "getTezPdf.jsp";
    private const string DownloadRoute = "TezGoster";
    private const string DownloadPrefix = DownloadRoute + "?key=";
    private const string AllowedIcon = "image/pdfizinli.png";

    internal static Uri CardAddress(byte[] bytes)
    {
        using var html = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        var cards = html.QuerySelectorAll("#results-body .result-card").Take(2).ToArray();
        if (cards is not [var card] || !IsOpaqueIdentifier(card.GetAttribute("data-kayitno")) ||
            !IsOpaqueIdentifier(card.GetAttribute("data-tezno")))
            throw YokThesisMarkup.Changed();
        var record = card.GetAttribute("data-kayitno");
        var thesis = card.GetAttribute("data-tezno");
        return new Uri(YokThesisSearchClient.Home, CardRoute + "?kayitNo=" + record + "&tezNo=" + thesis);
    }

    internal static Uri DownloadAddress(byte[] bytes)
    {
        using var html = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        var links = html.QuerySelectorAll(".pdf-container > a").Take(2).ToArray();
        if (links is not [var link] || link.QuerySelector("img")?.GetAttribute("src") != AllowedIcon ||
            link.GetAttribute("href") is not { } href || !href.StartsWith(DownloadPrefix, StringComparison.Ordinal) ||
            !IsOpaqueIdentifier(href[DownloadPrefix.Length..]))
            throw new ResearchFailure("thesis-pdf-unavailable", ResearchMessages.Get(ResearchMessages.YokThesisPdfPermission));
        return new Uri(YokThesisSearchClient.Home, href);
    }

    internal static int Verify(byte[] bytes, string title, CancellationToken cancellation)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw Unverified();
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            var expected = Identity(title);
            if (expected.Length < 6)
                throw Unverified();
            for (var page = 1; page <= Math.Min(pdf.NumberOfPages, 3); page++)
            {
                cancellation.ThrowIfCancellationRequested();
                var actual = Identity(ContentOrderTextExtractor.GetText(pdf.GetPage(page)));
                if (actual.Contains(expected, StringComparison.Ordinal))
                    return pdf.NumberOfPages;
            }
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw Unverified();
        }
        throw Unverified();
    }

    private static string Identity(string value) => new(SearchText.FoldTurkish(value).Where(char.IsLetterOrDigit).ToArray());

    private static bool IsOpaqueIdentifier(string? value) =>
        value is { Length: >= 16 and <= 128 } &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static ResearchFailure Unverified() =>
        new("identity-unverified", ResearchMessages.Get(ResearchMessages.YokThesisPdfIdentity));
}
