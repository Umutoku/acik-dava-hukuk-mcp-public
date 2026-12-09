using System.Text;

namespace AcikDava.HukukMcp;

internal static class VaultDocumentText
{
    private const string PdfText = "pdf-text";
    private const string PdfOcr = "pdf-ocr";

    internal static VaultText Extract(VaultDocument document, CancellationToken cancellation, VaultPdfOcr? ocr = null)
    {
        var method = document.Extension switch
        {
            LocalDocumentText.PdfExtension => PdfText,
            LocalDocumentText.WordExtension => "docx-text",
            _ => "utf8-text"
        };
        var spans = new List<VaultPassage>();
        var failureMessage = ResearchMessages.PetitionUnreadable;
        int start = 0;
        try
        {
            var ocrPage = 0;
            var ocrCount = 0;
            var (text, partial) = document.Extension == LocalDocumentText.PdfExtension
                ? DocumentText.Pdf(document.Content, cancellation, observePage: ObservePage,
                    readEmptyPage: ocr is null ? null : (pdf, page) =>
                    {
                        var recognized = ocr.Read(pdf, page, cancellation);
                        if (recognized.Length > 0)
                            ocrPage = page.Number;
                        return recognized;
                    })
                : LocalDocumentText.Read("document" + document.Extension, document.Content, cancellation);
            if (ocrCount > 0)
                method = ocrCount == spans.Count ? PdfOcr : "pdf-text+ocr";
            if (document.Extension != LocalDocumentText.PdfExtension)
                text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            int end = Math.Min(DocumentText.MaximumLength, text.Length);
            if (end < text.Length && char.IsLowSurrogate(text[end]))
                end--;
            partial |= end < text.Length;
            text = text[..end];
            if (string.IsNullOrWhiteSpace(text))
            {
                if (partial && document.Extension == LocalDocumentText.PdfExtension)
                    failureMessage = ResearchMessages.VaultPdfTextMissing;
                throw new InvalidDataException();
            }
            if (document.Extension != LocalDocumentText.PdfExtension)
            {
                start = 0;
                foreach (var line in text.Split('\n'))
                {
                    if (line.Length > 0)
                        spans.Add(new(spans.Count + 1, null, method, start, line.Length));
                    start += line.Length + 1;
                }
            }
            return new(text, PrivateVault.Hash(Encoding.UTF8.GetBytes(text)), method, partial, spans);

            void ObservePage(int page, string content)
            {
                if (content.Length > 0)
                {
                    var pageMethod = page == ocrPage ? PdfOcr : PdfText;
                    if (pageMethod == PdfOcr)
                        ocrCount++;
                    spans.Add(new(spans.Count + 1, page, pageMethod, start, content.Length));
                }
                start += content.Length + 1;
            }
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            throw PrivateVault.Fail("document-unreadable", failureMessage);
        }
    }

    internal sealed record VaultPassage(int Number, int? Page, string Method, int Start, int Length);
    internal sealed record VaultText(string Text, string Hash, string Method, bool Partial, IReadOnlyList<VaultPassage> Passages);
}
