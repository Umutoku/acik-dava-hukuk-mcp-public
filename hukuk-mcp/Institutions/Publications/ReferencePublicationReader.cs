using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class ReferencePublicationReader
{
    private const int ExcerptLimit = 6000;

    internal static (string Title, string Text) Read(
        string source, ReferencePublication publication, byte[] bytes, CancellationToken cancellation)
    {
        try
        {
            return source switch
            {
                ReferencePublicationSources.LandRegistry => ReadLandRegistry(publication, bytes),
                ReferencePublicationSources.Canada or ReferencePublicationSources.Ecfr => ReadXml(source, publication, bytes),
                _ => ReadPublication(publication, bytes, cancellation)
            };
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    private static (string, string) ReadLandRegistry(ReferencePublication publication, byte[] bytes)
    {
        using var document = RegulatorPublicationMarkup.Parse(bytes);
        var heading = document.QuerySelectorAll("h1").SingleOrDefault(node =>
            SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(node.TextContent)) ==
            SearchText.FoldTurkish(publication.Title)) ?? throw Changed();
        // The published heading and article are inside a server-rendered fragment.
        var fragment = heading.Closest("div[hidden]") ?? document.Body;
        var article = fragment?.QuerySelectorAll("article").SingleOrDefault() ?? throw Changed();
        if (!Contains(SearchText.FoldTurkish(fragment!.TextContent), publication.EvidenceMarker))
            throw Changed();
        foreach (var node in article.QuerySelectorAll("script, style, template, [hidden]"))
            node.Remove();
        var excerpt = RegulatorPublicationMarkup.Compact(article.TextContent);
        if (excerpt.Length == 0)
            throw Changed();
        return (publication.Title, Limit(excerpt));
    }

    private static (string, string) ReadPublication(ReferencePublication publication, byte[] bytes, CancellationToken cancellation)
    {
        var text = publication.MediaType == ReferencePublicationSources.Pdf
            ? DocumentText.Pdf(bytes, cancellation).Text
            : DocumentText.Html(bytes, cancellation);
        text = Whitespace().Replace(text, " ").Trim();
        var normalized = SearchText.FoldTurkish(text);
        var marker = publication.Title;
        var index = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (!Contains(normalized, marker) || !Contains(normalized, publication.EvidenceMarker) ||
            publication.Host == OfficialBudgetHosts.ConsumerCouncil && !Contains(normalized, "altında") ||
            publication.MediaType == ReferencePublicationSources.Pdf && !Contains(normalized, publication.GazetteIssue))
            throw Changed();

        return (publication.Title, Limit(text[Math.Max(0, index)..]));
    }

    private static (string, string) ReadXml(string source, ReferencePublication publication, byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = 8_000_000
        });
        var root = XDocument.Load(reader).Root ?? throw Changed();
        return source == ReferencePublicationSources.Canada
            ? ReadCanada(root, publication.Identifier)
            : ReadCfr(root, publication.Identifier);
    }

    private static (string, string) ReadCanada(XElement root, string identifier)
    {
        var identification = root.Elements().SingleOrDefault(node => node.Name.LocalName == "Identification");
        if (root.Name.LocalName != "Statute" || identification is null ||
            !identification.Descendants().Any(node =>
                node.Name.LocalName == "ConsolidatedNumber" &&
                string.Equals(node.Value.Trim(), identifier, StringComparison.OrdinalIgnoreCase)))
            throw Changed();
        var title = identification.Elements().FirstOrDefault(node => node.Name.LocalName == "ShortTitle")?.Value ??
            identification.Elements().FirstOrDefault(node => node.Name.LocalName == "LongTitle")?.Value;
        var body = root.Elements().SingleOrDefault(node => node.Name.LocalName == "Body") ?? throw Changed();
        return FromXml(title, body, "Text");
    }

    private static (string, string) ReadCfr(XElement root, string identifier)
    {
        var parts = identifier.Split(' ');
        var part = root.DescendantsAndSelf().FirstOrDefault(node =>
            string.Equals(node.Attribute("TYPE")?.Value, "PART", StringComparison.OrdinalIgnoreCase) &&
            node.Attribute("N")?.Value == parts[1]) ?? throw Changed();
        var title = part.Elements().FirstOrDefault(node => node.Name.LocalName == "HEAD")?.Value;
        return FromXml(title, part, "P");
    }

    private static (string, string) FromXml(string? title, XElement element, string textTag)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw Changed();
        var text = string.Join('\n', element.Descendants().Where(node => node.Name.LocalName == textTag)
            .Select(node => node.Value.Trim()).Take(32));
        if (text.Length == 0)
            throw Changed();
        return (DocumentText.Clean(title), Limit(text));
    }

    private static bool Contains(string text, string marker) =>
        marker.Length == 0 || text.Contains(SearchText.FoldTurkish(marker), StringComparison.Ordinal);

    private static string Limit(string text) => text[..Math.Min(text.Length, ExcerptLimit)].Trim();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.ReferencePublicationResponse));
}
