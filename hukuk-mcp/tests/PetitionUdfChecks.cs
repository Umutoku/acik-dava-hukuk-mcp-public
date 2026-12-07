using System.IO.Compression;
using System.Xml.Linq;
using AcikDava.HukukMcp;

internal static class PetitionUdfChecks
{
    internal static void Run()
    {
        const string title = "ŞİKÂYET DİLEKÇESİ";
        const string body = "Sınama: ÇĞİÖŞÜçğıöşü & < > ]]> 🚩";
        const string next = "İkinci satır";
        var bytes = PetitionUdf.Write([
            new(PetitionParagraphRole.Title, title),
            new(PetitionParagraphRole.Body, body + "\r\n" + next)
        ]);
        using var file = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        if (file.Entries.Count != 1 || file.Entries.Single().FullName != "content.xml")
            throw new InvalidOperationException("Expected one unsigned UDF content entry.");

        using var stream = file.Entries.Single().Open();
        var root = XDocument.Load(stream).Root!;
        var text = root.Element("content")!.Value;
        var paragraphs = root.Element("elements")!.Elements("paragraph").ToArray();
        if ((string?)root.Attribute("format_id") != "1.8" || paragraphs.Length != 3 ||
            text != $"{title}\n{body}\n{next}\n" ||
            (string?)root.Element("properties")?.Element("pageFormat")?.Attribute("mediaSizeName") != "1" ||
            (string?)paragraphs[0].Attribute("Alignment") != "1")
            throw new InvalidOperationException("Expected UDF Unicode, A4 page format and centered title.");

        var expectedOffset = 0;
        foreach (var (paragraph, line) in paragraphs.Zip(new[] { title, body, next }))
        {
            var segment = paragraph.Element("content")!;
            var offset = (int)segment.Attribute("startOffset")!;
            var length = (int)segment.Attribute("length")!;
            if (offset != expectedOffset || text.Substring(offset, length) != line + "\n")
                throw new InvalidOperationException("Expected contiguous UTF-16 UDF paragraph offsets.");
            expectedOffset += length;
        }
    }
}
