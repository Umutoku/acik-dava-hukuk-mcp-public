using System.Text;

namespace AcikDava.HukukMcp;

internal static class VaultDocumentText
{
    internal static VaultText Extract(VaultDocument document, CancellationToken cancellation)
    {
        var method = document.Extension switch
        {
            LocalDocumentText.PdfExtension => "pdf-text",
            LocalDocumentText.WordExtension => "docx-text",
            _ => "utf8-text"
        };
        var spans = new List<VaultPassage>();
        int start = 0;
        try
        {
            var (text, partial) = LocalDocumentText.Read("document" + document.Extension, document.Content, cancellation,
                observePage: (page, content) =>
                {
                    if (content.Length > 0)
                        spans.Add(new(spans.Count + 1, page, method, start, content.Length));
                    start += content.Length + 1;
                });
            if (document.Extension != LocalDocumentText.PdfExtension)
                text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            int end = Math.Min(DocumentText.MaximumLength, text.Length);
            if (end < text.Length && char.IsLowSurrogate(text[end]))
                end--;
            partial |= end < text.Length;
            text = text[..end];
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidDataException();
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
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            throw PrivateVault.Fail("document-unreadable", ResearchMessages.PetitionUnreadable);
        }
    }

    internal sealed record VaultPassage(int Number, int? Page, string Method, int Start, int Length);
    internal sealed record VaultText(string Text, string Hash, string Method, bool Partial, IReadOnlyList<VaultPassage> Passages);
}
