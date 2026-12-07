using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal sealed partial record GovInfoConstitutionId(string Year, bool Supplement)
{
    private const string Series = "GPO-CONAN-";
    private const string SupplementSuffix = "-SUPP";
    private const string Origin = "https://" + OfficialBudgetHosts.GovInfo;

    internal string Package => Series + Year + (Supplement ? SupplementSuffix : "");
    internal Uri MetadataAddress => new($"{Origin}/metadata/pkg/{Package}/mods.xml");
    internal string DetailsUrl => $"{Origin}/app/details/{Package}";
    internal string PdfUrl => $"{Origin}/content/pkg/{Package}/pdf/{Package}.pdf";

    internal static GovInfoConstitutionId? Parse(string query)
    {
        var match = Pattern().Match(query);
        return match.Success && query.All(char.IsAscii)
            ? new(match.Groups["year"].Value, match.Groups["supplement"].Success) : null;
    }

    [GeneratedRegex(@"\A" + Series + @"(?<year>199[2-9]|20[0-9]{2})(?<supplement>" + SupplementSuffix + @")?\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();
}

internal static partial class GovInfoConstitutionMods
{
    private const string RecordSource = "DGPO";
    private const string Collection = "GPO";
    private const string DocumentClass = "SDOC";
    private const string TitlePrefix = "Constitution of the United States of America:";
    private const string TitleSubject = "Analysis and Interpretation";
    private static readonly XNamespace Mods = GovInfoPublicationMods.Mods;

    internal static SearchDocument Read(GovInfoConstitutionId id, byte[] bytes, DateTimeOffset retrievedAt)
    {
        var root = GovInfoPublicationMods.ReadRoot(bytes);
        var extensions = root.Elements(Mods + "extension").ToArray();
        var title = GovInfoPublicationMods.Value(root.Elements(Mods + "titleInfo")
            .Where(element => element.Attribute("type") is null).Elements(Mods + "title"));
        var origins = root.Elements(Mods + "originInfo").ToArray();
        var date = GovInfoPublicationMods.Value(origins.Elements(Mods + "dateIssued"));
        var publisher = GovInfoPublicationMods.Value(origins.Elements(Mods + "publisher"));
        var records = root.Elements(Mods + "recordInfo").Elements(Mods + "recordIdentifier")
            .Where(field => (string?)field.Attribute("source") == RecordSource);
        if (GovInfoPublicationMods.Value(extensions.Elements(Mods + "collectionCode")) != Collection ||
            GovInfoPublicationMods.Value(extensions.Elements(Mods + "docClass")) != DocumentClass ||
            GovInfoPublicationMods.Value(extensions.Elements(Mods + "accessId")) != id.Package ||
            GovInfoPublicationMods.Value(records) != id.Package || Identifier(root, "uri") != id.DetailsUrl ||
            !title.StartsWith(TitlePrefix, StringComparison.OrdinalIgnoreCase) ||
            !title.Contains(TitleSubject, StringComparison.OrdinalIgnoreCase) || publisher.Length == 0 ||
            !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw GovInfoPublicationMods.Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-govinfo-constitution-annotated-mods",
            ["documentKind"] = "us-constitution-annotated",
            ["packageId"] = id.Package,
            ["editionYear"] = id.Year,
            ["editionType"] = id.Supplement ? "supplement" : "edition",
            ["dateIssued"] = date,
            ["metadataUrl"] = id.MetadataAddress.AbsoluteUri,
            ["textScope"] = "metadata-only"
        };
        var citation = Identifier(root, "preferred citation");
        if (SenateCitation().IsMatch(citation))
            details["senateDocumentCitation"] = citation;
        if (root.Elements(Mods + "location").Elements(Mods + "url").Any(field => field.Value.Trim() == id.PdfUrl))
            details["pdfUrl"] = id.PdfUrl;
        return new SearchDocument($"{GovInfoPublicationSearchClient.Source}:{id.Package}",
            GovInfoPublicationSearchClient.Source, title, id.DetailsUrl, publisher, id.Package, id.Package,
            date, retrievedAt, Convert.ToHexStringLower(SHA256.HashData(bytes))) { Details = details };
    }

    private static string Identifier(XElement root, string type) =>
        GovInfoPublicationMods.Value(root.Elements(Mods + "identifier").Where(field => (string?)field.Attribute("type") == type));

    [GeneratedRegex(@"\AS\. Doc\. [1-9][0-9]{0,2}-[1-9][0-9]{0,4}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SenateCitation();
}
