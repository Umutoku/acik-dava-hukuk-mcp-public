using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static class LocalDocumentText
{
    internal const string PdfExtension = ".pdf";
    internal const string WordExtension = ".docx";
    internal static readonly XNamespace Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private const int MaximumXmlBytes = 2 * 1024 * 1024;

    internal static (string Text, bool Partial) Read(string file, byte[] bytes, CancellationToken cancellation,
        bool addPageMarkers = false, Action<int, string>? observePage = null)
    {
        return Path.GetExtension(file).ToLowerInvariant() switch
        {
            PdfExtension => DocumentText.Pdf(bytes, cancellation, addPageMarkers, observePage),
            WordExtension => (ReadWord(bytes, cancellation), false),
            _ => (Utf8.GetString(bytes).TrimStart('\uFEFF'), false)
        };
    }

    private static string ReadWord(byte[] bytes, CancellationToken cancellation)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        var entry = zip.Entries.SingleOrDefault(member => member.FullName == "word/document.xml");
        if (entry is null || entry.Length is <= 0 or > MaximumXmlBytes)
            throw new InvalidDataException();
        using var reader = XmlReader.Create(entry.Open(), new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            CloseInput = true,
            MaxCharactersInDocument = MaximumXmlBytes
        });
        var document = XDocument.Load(reader);
        var body = document.Root?.Element(Word + "body") ?? throw new InvalidDataException();
        var paragraphs = new List<string>();
        foreach (var paragraph in body.Descendants(Word + "p"))
        {
            cancellation.ThrowIfCancellationRequested();
            paragraphs.Add(string.Concat(paragraph.Descendants()
                .Where(node => !node.Ancestors(Word + "del").Any() && !node.Ancestors(Word + "moveFrom").Any())
                .Select(node => node.Name == Word + "t" ? node.Value : node.Name == Word + "tab" ? " " :
                    node.Name == Word + "br" ? "\n" : "")));
        }
        return string.Join('\n', paragraphs);
    }
}
