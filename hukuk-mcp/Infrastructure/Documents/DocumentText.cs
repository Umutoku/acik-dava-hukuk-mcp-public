using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static class DocumentText
{
    internal const int MaximumLength = 300_000;
    private const int StatuteIndexLimit = 1_500_000;
    private static readonly Regex AccessFooter = new(
        @"(?im)^.*(?:vatandas\.uyap\.gov\.tr|e[- ]?devlet\s+kapısı).*?(?:ile\s+erişebilirsiniz|doğrulama\s+kodu).*?$",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    internal static string Html(byte[] bytes, CancellationToken token)
    {
        using var document = new HtmlParser().ParseDocument(new UTF8Encoding(false, true).GetString(bytes));
        foreach (var unsafeNode in document.QuerySelectorAll("script, style, iframe, object, embed, noscript, template, [hidden]"))
        {
            unsafeNode.Remove();
        }

        var result = new StringBuilder();
        var pending = new Stack<(INode? Node, bool End)>();
        pending.Push((document.Body, false));
        while (pending.TryPop(out var entry))
        {
            token.ThrowIfCancellationRequested();
            if (entry.End)
            {
                result.AppendLine();
                continue;
            }

            if (entry.Node is IText text)
            {
                result.Append(text.Data);
            }

            if (entry.Node is IElement element && element.LocalName is "br" or "p" or "div" or "li" or "tr" or "h1" or "h2" or "h3")
            {
                result.AppendLine();
                pending.Push((null, true));
            }

            if (entry.Node is not null)
            {
                for (var index = entry.Node.ChildNodes.Length - 1; index >= 0; index--)
                {
                    pending.Push((entry.Node.ChildNodes[index], false));
                }
            }
        }

        return Clean(result.ToString());
    }

    internal static (string Text, bool Partial) Pdf(byte[] bytes, CancellationToken token, bool addPageMarkers = false,
        Action<int, string>? observePage = null, Func<PdfDocument, Page, string>? readEmptyPage = null) =>
        ExtractPdf(bytes, token, MaximumLength, addPageMarkers, observePage, readEmptyPage);

    // Keep long official statutes searchable without changing private document or response limits.
    internal static (string Text, bool Partial) StatuteIndex(byte[] bytes, CancellationToken token) =>
        ExtractPdf(bytes, token, StatuteIndexLimit, true, null, null);

    private static (string Text, bool Partial) ExtractPdf(byte[] bytes, CancellationToken token, int limit,
        bool addPageMarkers, Action<int, string>? observePage, Func<PdfDocument, Page, string>? readEmptyPage)
    {
        using var pdf = OpenPdf(bytes);
        var result = new StringBuilder();
        var partial = false;
        foreach (var page in pdf.GetPages())
        {
            token.ThrowIfCancellationRequested();
            if (page.Number > 600)
            {
                return (result.ToString(), true);
            }

            var text = Clean(ContentOrderTextExtractor.GetText(page));
            if (text.Length == 0 && readEmptyPage is not null)
                text = readEmptyPage(pdf, page);
            partial |= text.Length == 0;
            observePage?.Invoke(page.Number, text);
            if (addPageMarkers)
            {
                result.Append($"[Sayfa {page.Number}]\n");
            }

            result.Append(text).Append('\n');
            if (result.Length > limit)
            {
                return (result.ToString(), true);
            }
        }

        return (result.ToString(), partial);
    }

    internal static string PdfPage(byte[] bytes, int page, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var pdf = OpenPdf(bytes);
        if (page < 1 || page > pdf.NumberOfPages)
            return "";
        return Clean(ContentOrderTextExtractor.GetText(pdf.GetPage(page)));
    }

    private static PdfDocument OpenPdf(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw new ResearchFailure("source-changed", "Kaynak geçerli PDF imzası döndürmedi.");

        return PdfDocument.Open(bytes);
    }

    internal static string Clean(string text) => AccessFooter.Replace(text.Replace("\r\n", "\n").Replace('\r', '\n'), "").Trim();
}
