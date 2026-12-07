using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static partial class UkLegislationXml
{
    private const int MaxTextLength = 24_000;
    private const string Attribution = "Contains public sector information licensed under the Open Government Licence v3.0.";
    private const string Licence = "https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/";
    private const string UkPublicAct = "UnitedKingdomPublicGeneralAct";
    private const string Parliament = "UK Parliament";
    private const string PointInTime = "point-in-time";
    private const string AsEnacted = "as-enacted";
    private const string Proof = "official-uk-legislation-xml";
    private static readonly XNamespace Leg = "http://www.legislation.gov.uk/namespaces/legislation";
    private static readonly XNamespace Ukm = "http://www.legislation.gov.uk/namespaces/metadata";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly XNamespace Dct = "http://purl.org/dc/terms/";

    internal static (SearchDocument Document, string? Incomplete) Read(
        UkLegislationSection section, byte[] bytes, DateTimeOffset retrievedAt)
    {
        var root = ReadRoot(bytes);
        var original = section.Date is null;
        var (title, enactmentDate, primary) = ReadIdentity(root, section, original);
        var provision = FindProvision(root, section);
        var alternateExtents = provision.DescendantsAndSelf().Any(node => node.Attribute("AltVersionRefs") is not null);
        var matchingProvision = provision.AncestorsAndSelf().All(MatchesDate);
        var text = matchingProvision ? ReadProvisionText(provision) : "";
        var limited = text.Length > MaxTextLength;
        var textScope = text.Length == 0 ? "metadata-only" : limited ? "bounded-excerpt" : "provision-extract";
        var details = Describe(section, primary, provision, enactmentDate, original, textScope, alternateExtents, matchingProvision);

        var state = text.Length == 0 ? "official-xml-metadata" : "official-xml-extract";
        var document = new SearchDocument(
            $"{UkLegislationSearchClient.Source}:{section.Identity}:{section.Edition}", UkLegislationSearchClient.Source,
            title, section.EditionAddress.AbsoluteUri, Parliament, "", section.Identity,
            original ? enactmentDate : section.Edition, retrievedAt,
            Convert.ToHexStringLower(SHA256.HashData(bytes)), limited ? text[..MaxTextLength] : text, state)
        {
            LegislationType = UkPublicAct,
            Details = details
        };
        return (document, alternateExtents || !matchingProvision || text.Length == 0
            ? ResearchMessages.Get(ResearchMessages.UkLegislationScope) : null);
    }

    private static (string Title, string EnactmentDate, XElement Primary) ReadIdentity(
        XElement root, UkLegislationSection section, bool original)
    {
        var metadata = root.Element(Ukm + "Metadata") ?? throw Changed();
        var primary = metadata.Element(Ukm + "PrimaryMetadata") ?? throw Changed();
        var classification = primary.Element(Ukm + "DocumentClassification") ?? throw Changed();
        var title = (string?)metadata.Element(Dc + "title");
        var enactmentDate = (string?)primary.Element(Ukm + "EnactmentDate")?.Attribute("Date");
        if (string.IsNullOrWhiteSpace(title) || title.Length > 400 ||
            !UriMatches((string?)root.Attribute("DocumentURI"), $"{section.ActPath}/{section.Edition}") ||
            !UriMatches((string?)metadata.Element(Dc + "identifier"), section.EditionPath) ||
            (string?)primary.Element(Ukm + "Year")?.Attribute("Value") != section.Year ||
            (string?)primary.Element(Ukm + "Number")?.Attribute("Value") != section.Number ||
            (string?)classification.Element(Ukm + "DocumentMainType")?.Attribute("Value") != UkPublicAct ||
            (string?)classification.Element(Ukm + "DocumentStatus")?.Attribute("Value") != (original ? "final" : "revised") ||
            !DateOnly.TryParseExact(enactmentDate, UkLegislationSection.DateFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _) ||
            !original && (string?)metadata.Element(Dct + "valid") != section.Edition)
            throw Changed();
        return (title.Trim(), enactmentDate!, primary);
    }

    private static Dictionary<string, string> Describe(UkLegislationSection section, XElement primary, XElement provision,
        string enactmentDate, bool original, string textScope, bool alternateExtents, bool matchingProvision)
    {
        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["documentKind"] = UkLegislationSearchClient.Scope,
            ["documentIdentifier"] = section.Identity,
            ["sectionNumber"] = section.Provision,
            ["edition"] = original ? AsEnacted : PointInTime,
            ["enactmentDate"] = enactmentDate,
            ["proof"] = Proof,
            ["documentUrl"] = section.XmlAddress.AbsoluteUri,
            ["textScope"] = textScope,
            ["attribution"] = Attribution,
            ["licenceUrl"] = Licence,
        };
        if (!original)
            details["pointInTime"] = section.Edition;
        if (provision.Attribute("Status") is { } status)
            details["publisherProvisionStatus"] = status.Value;
        if ((string?)provision.Attribute("RestrictExtent") is { } extent)
            details["publisherExtent"] = extent;
        if (alternateExtents)
            details["concurrentExtentVersions"] = "true";
        if (!matchingProvision)
            details["publisherDateMatch"] = "false";
        if (primary.Element(Ukm + "UnappliedEffects")?.Elements(Ukm + "UnappliedEffect").Any() == true)
            details["publisherListsUnappliedEffects"] = "true";
        return details;
    }

    private static XElement ReadRoot(byte[] bytes)
    {
        try
        {
            using var input = new MemoryStream(bytes);
            using var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 2 * 1024 * 1024
            });
            var root = XDocument.Load(reader).Root;
            return root?.Name == Leg + "Legislation" ? root : throw Changed();
        }
        catch (XmlException)
        {
            throw Changed();
        }
    }

    private static XElement FindProvision(XElement root, UkLegislationSection section)
    {
        var document = root.Element(Leg + "Primary") ?? throw Changed();
        var matches = document.Descendants(Leg + "P1").Where(node =>
            UriMatches((string?)node.Attribute("DocumentURI"), section.EditionPath) &&
            UriMatches((string?)node.Attribute("IdURI"), $"/id/{section.Identity}") &&
            string.Equals((string?)node.Element(Leg + "Pnumber"), section.Provision,
                StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : throw Changed();
    }

    private static bool UriMatches(string? value, string path) =>
        string.Equals(value, "http://" + OfficialBudgetHosts.UkLegislation + path, StringComparison.Ordinal) ||
        string.Equals(value, "https://" + OfficialBudgetHosts.UkLegislation + path, StringComparison.Ordinal);

    private static bool MatchesDate(XElement node) =>
        !string.Equals((string?)node.Attribute("Match"), "false", StringComparison.OrdinalIgnoreCase);

    private static string ReadProvisionText(XElement provision)
    {
        var blocks = provision.Descendants()
            .Where(node => (node.Name == Leg + "Pnumber" || node.Name == Leg + "Text") &&
                node.AncestorsAndSelf().All(MatchesDate)).ToArray();
        if (!blocks.Any(node => node.Name == Leg + "Text" && !string.IsNullOrWhiteSpace(node.Value)))
            return "";
        return string.Join('\n', blocks.Select(node => Whitespace().Replace(node.Value, " ").Trim())
            .Where(value => value.Length != 0));
    }

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.UkLegislationResponse));

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
