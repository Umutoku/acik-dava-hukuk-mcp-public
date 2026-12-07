using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static class DocumentText
{
    internal const int MaximumLength = 300_000;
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
        Action<int, string>? observePage = null)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
        {
            throw new ResearchFailure("source-changed", "Kaynak geçerli PDF imzası döndürmedi.");
        }

        using var pdf = PdfDocument.Open(bytes);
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
            partial |= text.Length == 0;
            observePage?.Invoke(page.Number, text);
            if (addPageMarkers)
            {
                result.Append($"[Sayfa {page.Number}]\n");
            }

            result.Append(text).Append('\n');
            if (result.Length > MaximumLength)
            {
                return (result.ToString(), true);
            }
        }

        return (result.ToString(), partial);
    }

    internal static string Clean(string text) => AccessFooter.Replace(text.Replace("\r\n", "\n").Replace('\r', '\n'), "").Trim();
}
