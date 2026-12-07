using System.Globalization;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static class GovInfoBillStatusXml
{
    private const string Publisher = "U.S. Government Publishing Office";
    private const string Proof = "official-govinfo-bill-status-xml";
    private const string DateFormat = "yyyy-MM-dd";
    private const int RecentActionLimit = 5;

    internal static SearchDocument Read(GovInfoBillStatusId id, byte[] bytes, DateTimeOffset retrievedAt)
    {
        var bill = ReadBill(bytes);
        if (Field(bill, "congress") != id.Congress ||
            !Field(bill, "type").Equals(id.BillType, StringComparison.OrdinalIgnoreCase) ||
            Field(bill, "number") != id.Number)
            throw Changed();

        var title = Field(bill, "title");
        var introduced = Field(bill, "introducedDate");
        var latestAction = Child(bill, "latestAction") ?? throw Changed();
        var actionDate = Field(latestAction, "actionDate");
        var action = Field(latestAction, "text");
        if (title.Length == 0 || action.Length == 0 ||
            !DateOnly.TryParseExact(introduced, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var introducedDay) ||
            !DateOnly.TryParseExact(actionDate, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var actionDay) ||
            actionDay < introducedDay)
            throw Changed();

        var citation = $"{GovInfoPublicationId.BillTypeLabel(id.BillType)} {id.Number}";
        var details = new Dictionary<string, string>
        {
            ["proof"] = Proof,
            ["documentKind"] = "us-congressional-bill-status",
            ["billNumber"] = citation,
            ["congressNumber"] = id.Congress,
            ["introducedDate"] = introduced,
            ["latestActionDate"] = actionDate,
            ["latestAction"] = action,
            ["metadataUrl"] = id.StatusAddress.AbsoluteUri,
            ["textScope"] = "metadata-only",
            ["hashScope"] = "bill-status-xml"
        };
        AddPublicLaw(bill, id.Congress, details);
        AddRecentActions(bill, introducedDay, actionDay, details);

        return new SearchDocument($"{GovInfoBillStatusSearchClient.Source}:{id.Identifier}",
            GovInfoBillStatusSearchClient.Source, title, id.StatusAddress.AbsoluteUri, Publisher,
            id.Identifier, citation, actionDate, retrievedAt, Convert.ToHexStringLower(SHA256.HashData(bytes)))
        {
            Details = details
        };
    }

    private static void AddRecentActions(XElement bill, DateOnly firstDay, DateOnly lastDay,
        Dictionary<string, string> details)
    {
        if (Child(bill, "actions") is not { } history)
            return;

        var actions = history.Elements("item")
            .Select(row => (Date: Field(row, "actionDate"), Text: Field(row, "text")))
            .Where(row => row.Text.Length != 0 &&
                DateOnly.TryParseExact(row.Date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) &&
                date >= firstDay && date <= lastDay)
            .Select(row => (row.Date, Text: string.Join(' ', row.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))))
            .Distinct()
            .OrderByDescending(row => row.Date, StringComparer.Ordinal)
            .Take(RecentActionLimit)
            .Select(row => $"{row.Date} {row.Text}")
            .ToArray();
        if (actions.Length != 0)
            details["recentActions"] = string.Join('\n', actions);
    }

    private static void AddPublicLaw(XElement bill, string congress, Dictionary<string, string> details)
    {
        var prefix = congress + "-";
        var publicLaws = Child(bill, "laws")?.Elements("item")
            .Where(law => Field(law, "type") == "Public Law").Select(law => Field(law, "number"))
            .Where(number => number.StartsWith(prefix, StringComparison.Ordinal) &&
                number.Length - prefix.Length is >= 1 and <= 6 &&
                number[prefix.Length..].All(char.IsAsciiDigit))
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        if (publicLaws is [var lawNumber])
        {
            var lawPackage = $"PLAW-{congress}publ{lawNumber[prefix.Length..]}";
            details["relatedPublicLawNumber"] = lawNumber;
            details["relatedPublicLawUrl"] = $"{GovInfoBillStatusId.Origin}/app/details/{lawPackage}";
        }
    }

    private static XElement ReadBill(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = GovInfoBillStatusSearchClient.MaxMetadataBytes
        });
        try
        {
            var root = XDocument.Load(reader).Root;
            return root?.Name == "billStatus" && Child(root, "bill") is { } bill ? bill : throw Changed();
        }
        catch (XmlException)
        {
            throw Changed();
        }
    }

    private static XElement? Child(XElement row, string name) =>
        row.Elements(name).Take(2).ToArray() is [var child] ? child : null;

    private static string Field(XElement row, string name)
    {
        var value = Child(row, name)?.Value.Trim() ?? "";
        return value.Length <= 1000 ? value : "";
    }

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.GovInfoBillStatusResponse));
}
