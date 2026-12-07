using System.Globalization;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static class GovInfoPublicationMods
{
    internal static readonly XNamespace Mods = "http://www.loc.gov/mods/v3";
    private const string RecordSource = "DGPO";
    private const string Proof = "official-govinfo-mods";
    private const string DateFormat = "yyyy-MM-dd";
    private const string LawKind = "us-federal-public-law";
    private const string BillKind = "us-congressional-bill-version";
    private const string ReportKind = "us-congressional-report";
    private const string TreatyKind = "us-senate-treaty-document";
    private const int MaxFieldLength = 1500;

    internal static SearchDocument Read(GovInfoPublicationId id, byte[] bytes, DateTimeOffset retrievedAt)
    {
        var root = ReadRoot(bytes);
        var extensions = root.Elements(Mods + "extension").ToArray();
        var recordIdentifiers = root.Elements(Mods + "recordInfo").Elements(Mods + "recordIdentifier");
        var detailAddresses = root.Elements(Mods + "identifier")
            .Where(element => (string?)element.Attribute("type") == "uri");
        if (Value(extensions.Elements(Mods + "collectionCode")) != id.Collection ||
            Value(extensions.Elements(Mods + "accessId")) != id.Package ||
            Value(extensions.Elements(Mods + "congress")) != id.Congress ||
            Value(extensions.Elements(Mods + "docClass")) != id.DocumentClass ||
            Value(recordIdentifiers.Where(element => (string?)element.Attribute("source") == RecordSource)) != id.Package ||
            Value(detailAddresses) != id.DetailsAddress.AbsoluteUri)
            throw Changed();

        var isBill = id.Collection == GovInfoPublicationId.BillCollection;
        var numberName = isBill ? "billNumber" : "number";
        if (Value(extensions.Elements(Mods + numberName)) != id.Number ||
            (isBill && Value(extensions.Elements(Mods + "billVersion")) != id.Version))
            throw Changed();

        var dateIssued = Value(root.Elements(Mods + "originInfo").Elements(Mods + "dateIssued"));
        var publisher = Value(root.Elements(Mods + "originInfo").Elements(Mods + "publisher"));
        var title = Value(root.Elements(Mods + "titleInfo")
            .Where(element => element.Attribute("type") is null).Elements(Mods + "title"));
        if (title.Length == 0 || publisher.Length == 0 ||
            !DateOnly.TryParseExact(dateIssued, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw Changed();

        var (citation, kind) = id.Collection switch
        {
            GovInfoPublicationId.LawCollection => ($"Public Law {id.Congress}-{id.Number}", LawKind),
            GovInfoPublicationId.ReportCollection => (id.ReportCitation, ReportKind),
            GovInfoPublicationId.CongressionalDocumentCollection => (id.TreatyCitation, TreatyKind),
            _ => ($"{GovInfoPublicationId.BillTypeLabel(id.DocumentClass)} {id.Number}", BillKind)
        };
        var details = new Dictionary<string, string>
        {
            ["proof"] = Proof,
            ["documentKind"] = kind,
            ["packageId"] = id.Package,
            ["congressNumber"] = id.Congress,
            ["metadataUrl"] = id.MetadataAddress.AbsoluteUri,
            ["dateIssued"] = dateIssued,
            ["textScope"] = "metadata-only",
            ["hashScope"] = "mods-xml"
        };
        if (id.IsLaw)
        {
            details["lawNumber"] = $"{id.Congress}-{id.Number}";
            details["approvalDate"] = dateIssued;
            var relatedBill = PrimaryBill(extensions, id.Congress);
            if (relatedBill.Length != 0) details["relatedBillNumber"] = relatedBill;
        }
        else if (id.IsReport)
        {
            AddReportDetails(details, root, extensions, id);
            details["publicationDate"] = dateIssued;
        }
        else if (id.IsTreaty)
        {
            AddTreatyDetails(details, root, extensions, id);
        }
        else
        {
            details["billNumber"] = citation;
            details["billVersion"] = id.Version!;
            details["publicationDate"] = dateIssued;
            var shortTitles = extensions.Elements(Mods + "shortTitle")
                .Where(element => (string?)element.Attribute("type") == "measure")
                .Select(element => element.Value.Trim()).Where(value => value.Length is > 0 and <= 240)
                .Distinct(StringComparer.Ordinal).Take(4).ToArray();
            if (shortTitles.Length != 0) details["shortTitles"] = string.Join(" | ", shortTitles);
        }

        AddRendition(details, root, id, "pdfUrl", "pdf", "pdf");
        AddRendition(details, root, id, "htmlUrl", "html", "htm");
        return new SearchDocument($"{GovInfoPublicationSearchClient.Source}:{id.Package}",
            GovInfoPublicationSearchClient.Source, title, id.DetailsAddress.AbsoluteUri,
            publisher, id.Package, citation, dateIssued, retrievedAt, Convert.ToHexStringLower(SHA256.HashData(bytes)))
        {
            Details = details
        };
    }

    private static void AddTreatyDetails(Dictionary<string, string> details, XElement root, XElement[] extensions,
        GovInfoPublicationId id)
    {
        const string Senate = "SENATE";
        if (Value(extensions.Elements(Mods + "chamber")) != Senate ||
            Value(root.Elements(Mods + "identifier").Where(field => (string?)field.Attribute("type") == "preferred citation")) != id.TreatyCitation)
            throw Changed();

        details["chamber"] = Senate;
        details["treatyDocumentCitation"] = id.TreatyCitation;
        details["recordScope"] = "submitted-to-us-senate";
        details["publicationDate"] = details["dateIssued"];
    }

    private static void AddReportDetails(Dictionary<string, string> details, XElement root, XElement[] extensions,
        GovInfoPublicationId id)
    {
        if (Value(extensions.Elements(Mods + "chamber")) != id.ReportChamber ||
            Value(root.Elements(Mods + "identifier").Where(field => (string?)field.Attribute("type") == "preferred citation")) != id.ReportCitation)
            throw Changed();

        details["reportNumber"] = id.ReportCitation;
        details["chamber"] = id.ReportChamber;
        var linked = extensions.Elements(Mods + "bill")
            .Where(bill => (string?)bill.Attribute("congress") == id.Congress &&
                (string?)bill.Attribute("context") == "PRIMARY")
            .Select(bill => (Type: ((string?)bill.Attribute("type") ?? "").ToLowerInvariant(),
                Number: (string?)bill.Attribute("number") ?? ""))
            .Distinct().Take(2).ToArray();
        if (linked is not [var target] || target.Number.Length is < 1 or > 6 ||
            target.Number[0] == '0' || !target.Number.All(char.IsAsciiDigit))
            return;
        var label = GovInfoPublicationId.BillTypeLabel(target.Type);
        if (label.Length == 0)
            return;

        details["relatedBillNumber"] = $"{label} {target.Number}";
        if (int.Parse(id.Congress, CultureInfo.InvariantCulture) >= 108)
        {
            var billStatus = new GovInfoBillStatusId(id.Congress, target.Type, target.Number);
            details["relatedBillStatusId"] = billStatus.Identifier;
        }
    }

    private static string PrimaryBill(IEnumerable<XElement> extensions, string congress)
    {
        var citations = extensions.Elements(Mods + "bill")
            .Where(bill => (string?)bill.Attribute("congress") == congress &&
                (string?)bill.Attribute("priority") == "primary")
            .Select(bill => (Type: GovInfoPublicationId.BillTypeLabel((string?)bill.Attribute("type") ?? ""),
                Number: (string?)bill.Attribute("number") ?? ""))
            .Where(bill => bill.Type.Length != 0 && bill.Number.Length is >= 1 and <= 6 &&
                bill.Number.All(char.IsAsciiDigit))
            .Select(bill => $"{bill.Type} {bill.Number}")
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return citations is [var citation] ? citation : "";
    }

    private static void AddRendition(Dictionary<string, string> details, XElement root, GovInfoPublicationId id,
        string key, string format, string extension)
    {
        var expected = id.RenditionAddress(format, extension).AbsoluteUri;
        if (root.Elements(Mods + "location").Elements(Mods + "url").Any(element => element.Value.Trim() == expected))
            details[key] = expected;
    }

    internal static XElement ReadRoot(byte[] bytes, int maxCharacters = GovInfoPublicationSearchClient.MaxMetadataBytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = maxCharacters
        });
        try
        {
            var root = XDocument.Load(reader).Root;
            return root is not null && root.Name == Mods + "mods" ? root : throw Changed();
        }
        catch (XmlException)
        {
            throw Changed();
        }
    }

    internal static string Value(IEnumerable<XElement> fields)
    {
        var values = fields.Select(field => field.Value.Trim()).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return values is [var value] && value.Length is > 0 and <= MaxFieldLength ? value : "";
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.GovInfoPublicationResponse));
}
