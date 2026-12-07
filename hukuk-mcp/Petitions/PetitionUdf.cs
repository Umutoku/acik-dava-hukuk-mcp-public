using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static class PetitionUdf
{
    internal const string Extension = ".udf";
    internal const string Format = "udf";
    private const string ContentPart = "content.xml";
    private const string FormatVersion = "1.8";
    private const string DefaultStyle = "hvl-default";
    private const string FontFamily = "Times New Roman";
    private const string FontSize = "12";
    private const string Margin = "56.7";

    internal static byte[] Write(IEnumerable<PetitionParagraph> paragraphs)
    {
        var content = new StringBuilder();
        var elements = new XElement("elements", new XAttribute("resolver", DefaultStyle));
        foreach (var paragraph in paragraphs)
        {
            var normalized = paragraph.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
            foreach (var line in normalized.Split('\n'))
            {
                elements.Add(Line(paragraph.Role, content.Length, line.Length + 1));
                content.Append(line).Append('\n');
            }
        }

        var template = new XElement("template", new XAttribute("format_id", FormatVersion),
            new XElement("content", new XText(content.ToString())),
            new XElement("properties", new XElement("pageFormat", new XAttribute("mediaSizeName", "1"),
                new XAttribute("paperOrientation", "1"), new XAttribute("leftMargin", Margin),
                new XAttribute("rightMargin", Margin), new XAttribute("topMargin", Margin),
                new XAttribute("bottomMargin", Margin), new XAttribute("headerFOffset", "20.0"),
                new XAttribute("footerFOffset", "20.0"))),
            elements,
            new XElement("styles", Style("default"), Style(DefaultStyle)));

        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(ContentPart, CompressionLevel.Optimal);
            using var stream = entry.Open();
            using var xml = XmlWriter.Create(stream, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                NewLineHandling = NewLineHandling.None
            });
            new XDocument(template).Save(xml);
        }
        return buffer.ToArray();
    }

    private static XElement Line(PetitionParagraphRole role, int offset, int length)
    {
        var title = role == PetitionParagraphRole.Title;
        var heading = title || role is PetitionParagraphRole.Heading or PetitionParagraphRole.Subheading;
        return new("paragraph", new XAttribute("Alignment", title ? "1" : "0"),
            new XAttribute("LineSpacing", "0.15"),
            new XElement("content", new XAttribute("startOffset", offset), new XAttribute("length", length),
                new XAttribute("family", FontFamily), new XAttribute("size", title ? "14" : FontSize),
                new XAttribute("bold", heading)));
    }

    private static XElement Style(string name) => new("style", new XAttribute("name", name),
        new XAttribute("family", FontFamily), new XAttribute("size", FontSize));
}
