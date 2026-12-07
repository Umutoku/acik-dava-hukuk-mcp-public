using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static class PetitionWord
{
    private static readonly XNamespace Word = LocalDocumentText.Word;
    private static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string RelationshipType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

    internal static byte[] Write(PetitionParagraph[] paragraphs)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            const string contentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.";
            Part(archive, "[Content_Types].xml", new(Types + "Types",
                new XElement(Types + "Default", new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(Types + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(Types + "Override", new XAttribute("PartName", "/word/document.xml"),
                    new XAttribute("ContentType", contentType + "document.main+xml")),
                new XElement(Types + "Override", new XAttribute("PartName", "/word/styles.xml"),
                    new XAttribute("ContentType", contentType + "styles+xml"))));
            Part(archive, "_rels/.rels", Link("officeDocument", "word/document.xml"));
            Part(archive, "word/_rels/document.xml.rels", Link("styles", "styles.xml"));
            Part(archive, "word/styles.xml", new(Word + "styles", new XAttribute(XNamespace.Xmlns + "w", Word),
                Style("Normal", "Normal", 22, 0, 125),
                Style("Title", "Title", 38, 0, 235, keepNext: true),
                Style("Heading1", "heading 1", 28, 230, 110, keepNext: true, level: 0),
                Style("Heading2", "heading 2", 23, 145, 85, keepNext: true, level: 1),
                Style("Evidence", "Evidence", 18, 0, 100)));
            Part(archive, "word/document.xml", new(Word + "document", new XAttribute(XNamespace.Xmlns + "w", Word),
                new XElement(Word + "body",
                    paragraphs.Select(Paragraph),
                    new XElement(Word + "sectPr",
                        new XElement(Word + "pgSz", new XAttribute(Word + "w", 11906), new XAttribute(Word + "h", 16838)),
                        new XElement(Word + "pgMar", new XAttribute(Word + "top", 1150), new XAttribute(Word + "bottom", 1150),
                            new XAttribute(Word + "left", 1250), new XAttribute(Word + "right", 1250),
                            new XAttribute(Word + "header", 500), new XAttribute(Word + "footer", 500), new XAttribute(Word + "gutter", 0))))));
        }
        return buffer.ToArray();
    }

    private static XElement Paragraph(PetitionParagraph paragraph)
    {
        var style = paragraph.Role switch
        {
            PetitionParagraphRole.Title => "Title",
            PetitionParagraphRole.Heading => "Heading1",
            PetitionParagraphRole.Subheading => "Heading2",
            PetitionParagraphRole.Detail => "Evidence",
            _ => "Normal"
        };
        return new(Word + "p", new XElement(Word + "pPr", Value("pStyle", style)),
            new XElement(Word + "r", new XElement(Word + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), paragraph.Text)));
    }

    private static XElement Style(string id, string name, int size, int before, int after, bool keepNext = false, int? level = null) =>
        new(Word + "style", new XAttribute(Word + "type", "paragraph"), new XAttribute(Word + "styleId", id),
            id == "Normal" ? new XAttribute(Word + "default", "1") : null,
            Value("name", name), id != "Normal" ? Value("basedOn", "Normal") : null,
            new XElement(Word + "pPr", keepNext ? new XElement(Word + "keepNext") : null,
                keepNext ? new XElement(Word + "keepLines") : null, new XElement(Word + "widowControl"),
                new XElement(Word + "spacing", new XAttribute(Word + "before", before), new XAttribute(Word + "after", after),
                    new XAttribute(Word + "line", 282), new XAttribute(Word + "lineRule", "auto")),
                level.HasValue ? Value("outlineLvl", level.Value) : null),
            new XElement(Word + "rPr", new XElement(Word + "rFonts", new XAttribute(Word + "ascii", "Arial"),
                new XAttribute(Word + "hAnsi", "Arial")), keepNext ? new XElement(Word + "b") : null,
                Value("color", "000000"), Value("sz", size), Value("lang", "tr-TR")));

    private static XElement Value(string name, object value) => new(Word + name, new XAttribute(Word + "val", value));

    private static XElement Link(string relation, string target) => new(Relationships + "Relationships",
        new XElement(Relationships + "Relationship", new XAttribute("Id", "rId1"),
            new XAttribute("Type", RelationshipType + relation), new XAttribute("Target", target)));

    private static void Part(ZipArchive archive, string name, XElement root)
    {
        using var stream = archive.CreateEntry(name).Open();
        using var xml = XmlWriter.Create(stream);
        root.WriteTo(xml);
    }
}
