using System.Security.Cryptography;
using System.Xml.Linq;
using static AcikDava.HukukMcp.GovInfoPublicationMods;

namespace AcikDava.HukukMcp;

internal static class GovInfoRecordMods
{
    internal const int MaximumBytes = 4 * 1024 * 1024;

    internal static SearchDocument Read(GovInfoRecordLocator record, byte[] bytes, DateTimeOffset observedAt)
    {
        var issue = ReadRoot(bytes, MaximumBytes);
        var issueMetadata = issue.Elements(Mods + "extension");
        if (Value(issueMetadata.Elements(Mods + "collectionCode")) != "CREC" ||
            Value(issueMetadata.Elements(Mods + "accessId")) != record.Package ||
            Value(issue.Elements(Mods + "recordInfo").Elements(Mods + "recordIdentifier")
                .Where(node => (string?)node.Attribute("source") == "DGPO")) != record.Package ||
            Value(issue.Elements(Mods + "originInfo").Elements(Mods + "dateIssued")) != record.DateIssued)
            throw Changed();

        var rows = issue.Elements(Mods + "relatedItem").Where(item => (string?)item.Attribute("type") == "constituent" &&
            Identifier(item, "uri") == record.DetailsAddress.AbsoluteUri).Take(2).ToArray();
        if (rows is not [var row] || Value(row.Elements(Mods + "titleInfo").Elements(Mods + "partName")) != record.Section ||
            Value(row.Elements(Mods + "part").Elements(Mods + "extent").Elements(Mods + "start")) != record.FirstPage)
            throw Changed();

        var title = Value(row.Elements(Mods + "titleInfo").Elements(Mods + "title"));
        var citation = Identifier(row, "preferred citation");
        var congress = Value(issueMetadata.Elements(Mods + "congress"));
        var volume = Value(issueMetadata.Elements(Mods + "volume"));
        if (title.Length == 0 || volume.Length == 0 || !volume.All(char.IsAsciiDigit) ||
            citation != $"{volume} Cong. Rec. {record.FirstPage}" || congress.Length != 3 || !congress.All(char.IsAsciiDigit))
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-govinfo-congressional-record-mods",
            ["documentKind"] = "us-congressional-record-granule",
            ["packageId"] = record.Package,
            ["granuleId"] = record.Granule,
            ["chamberSection"] = record.Section,
            ["congressNumber"] = congress,
            ["metadataUrl"] = record.MetadataAddress.AbsoluteUri,
            ["hashScope"] = "package-mods-xml"
        };
        if (record.Bill is { } bill)
        {
            var contexts = BillContexts(row, congress, bill);
            if (contexts.Length == 0)
                throw new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.GovInfoRecordBill));
            details["referencedBillNumber"] = $"{GovInfoPublicationId.BillTypeLabel(bill.BillType)} {bill.Number}";
            details["referencedBillStatusId"] = bill.Identifier;
            details["referenceContexts"] = string.Join(", ", contexts);
        }

        return new($"{GovInfoPublicationSearchClient.Source}:{record.Granule}", GovInfoPublicationSearchClient.Source,
            title, record.DetailsAddress.AbsoluteUri, "U.S. Government Publishing Office", record.Granule, citation,
            record.DateIssued, observedAt, Sha256: Convert.ToHexStringLower(SHA256.HashData(bytes))) { Details = details };
    }

    private static string[] BillContexts(XElement row, string congress, GovInfoBillStatusId id) => congress == id.Congress
        ? row.Elements(Mods + "extension").Elements(Mods + "bill")
            .Where(node => (string?)node.Attribute("congress") == congress && (string?)node.Attribute("number") == id.Number &&
                string.Equals((string?)node.Attribute("type"), id.BillType, StringComparison.OrdinalIgnoreCase))
            .Select(node => (string?)node.Attribute("context"))
            .OfType<string>().Where(context => context is "HEADERLINE" or "FIRSTPARAGRAPH" or "OTHER")
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()
        : [];

    private static string Identifier(XElement element, string type) =>
        Value(element.Elements(Mods + "identifier").Where(node => (string?)node.Attribute("type") == type));
}
