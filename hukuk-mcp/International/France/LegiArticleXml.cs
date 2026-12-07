using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal sealed record LegiArticleEdition(
    string ArticleId, string Number, string ArchiveState, DateOnly Start, DateOnly EndExclusive)
{
    internal bool Contains(DateOnly date) => date >= Start && date < EndExclusive;
}

internal sealed record LegiArticleXml(
    LegiArticleEdition Edition, LegiArticleEdition[] Versions, string LegalTextId, bool IsCode,
    string Text, string Sha256)
{
    internal const int MaximumBytes = 1024 * 1024;
    internal static readonly DateOnly OpenEndMarker = new(2999, 1, 1);
    private const string ArticlePrefix = "LEGIARTI";
    private const string Legi = "LEGI";
    private static readonly Regex Spaces = new(@"[^\S\n]+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static bool IsArticleId(string? value) => IsId(value, ArticlePrefix);

    internal static bool TryDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static bool IsId(string? value, string prefix) => value is { Length: 20 } &&
        value.StartsWith(prefix, StringComparison.Ordinal) && value[prefix.Length..].All(char.IsAsciiDigit);

    internal static LegiArticleXml Parse(byte[] bytes)
    {
        using var input = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaximumBytes
        });
        var root = XDocument.Load(reader).Root;
        if (root?.Name != "ARTICLE")
            throw Invalid();

        var meta = One(root, "META");
        var common = One(meta, "META_COMMUN");
        var properties = One(One(meta, "META_SPEC"), "META_ARTICLE");
        if (Scalar(common, "ORIGINE") != Legi || Scalar(common, "NATURE") != "Article")
            throw Invalid();

        var edition = ReadEdition(Scalar(common, "ID"), Scalar(properties, "NUM"), Scalar(properties, "ETAT"),
            Scalar(properties, "DATE_DEBUT"), Scalar(properties, "DATE_FIN"));
        var versions = ReadVersions(One(root, "VERSIONS"));
        if (!versions.Contains(edition))
            throw Invalid();

        var context = One(One(root, "CONTEXTE"), "TEXTE");
        var legalTextId = (string?)context.Attribute("cid");
        if (!IsId(legalTextId, "LEGITEXT") && !IsId(legalTextId, "JORFTEXT"))
            throw Invalid();

        var body = One(One(root, "BLOC_TEXTUEL"), "CONTENU");
        var text = ReadBody(body);
        return new(edition, versions, legalTextId!, (string?)context.Attribute("nature") == "CODE", text,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private static LegiArticleEdition[] ReadVersions(XElement versions)
    {
        var rows = versions.Elements("VERSION").Select(version => One(version, "LIEN_ART"))
            .Where(link => (string?)link.Attribute("origine") == Legi)
            .Select(link => ReadEdition((string?)link.Attribute("id"), (string?)link.Attribute("num"),
                (string?)link.Attribute("etat"), (string?)link.Attribute("debut"), (string?)link.Attribute("fin")))
            .ToArray();
        if (rows.DistinctBy(row => row.ArticleId).Count() != rows.Length)
            throw Invalid();
        return rows;
    }

    private static LegiArticleEdition ReadEdition(string? id, string? number, string? state, string? from, string? until)
    {
        if (!IsArticleId(id) || !LocalSearchRequest.SafeText(number, 80) ||
            state is null || !LocalSearchRequest.SafeText(state, 50) || !state.All(c => char.IsAsciiLetterUpper(c) || c == '_') ||
            !TryDate(from, out var start) || !TryDate(until, out var end) ||
            start >= end || end > OpenEndMarker)
            throw Invalid();
        return new(id!, number!, state, start, end);
    }

    private static XElement One(XElement parent, string name) => parent.Elements(name).Take(2).ToArray() is [var result]
        ? result : throw Invalid();

    private static string Scalar(XElement parent, string name)
    {
        var value = One(parent, name);
        return !value.HasElements ? value.Value.Trim() : throw Invalid();
    }

    private static string ReadBody(XElement body)
    {
        var text = new StringBuilder();
        var pending = new Stack<XNode?>(body.Nodes().Reverse());
        while (pending.TryPop(out var node))
        {
            if (node is null)
            {
                text.Append('\n');
                continue;
            }
            if (node is XText content)
                text.Append(content.Value.Replace('\n', ' '));
            if (node is not XElement element || element.Name.LocalName is "script" or "style")
                continue;
            if (element.Name.LocalName is "br" or "p" or "div" or "blockquote" or "li" or "tr")
            {
                text.Append('\n');
                pending.Push(null);
            }
            if (element.Name.LocalName is "td" or "th")
                text.Append(' ');
            foreach (var child in element.Nodes().Reverse())
                pending.Push(child);
        }
        return string.Join('\n', text.ToString().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => Spaces.Replace(line, " ")));
    }

    private static ResearchFailure Invalid() => new("invalid-legi-xml", ResearchMessages.Get(ResearchMessages.LegiInvalidXml));
}
