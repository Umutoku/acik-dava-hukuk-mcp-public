using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static partial class TradeRemedyWorkbook
{
    internal const string Media = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const int MaxPart = 5 * 1024 * 1024;
    private const string Workbook = "xl/workbook.xml";
    private const string WorkbookRelationships = "xl/_rels/workbook.xml.rels";
    private const string SharedStrings = "xl/sharedStrings.xml";
    private static readonly XNamespace Sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relation = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Package = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly DateOnly Epoch = new(1899, 12, 30);

    internal static TradeRemedyCase[] Read(Uri address, byte[] payload, TradeRemedyPhase phase)
    {
        if (!payload.AsSpan().StartsWith("PK\u0003\u0004"u8))
            throw TradeRemedySearchClient.Changed();
        try
        {
            using var stream = new MemoryStream(payload, writable: false);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            if (zip.Entries.Count is < 3 or > 160)
                throw TradeRemedySearchClient.Changed();
            var workbook = ReadPart(zip, Workbook);
            if ((string?)workbook.Root?.Element(Sheet + "workbookPr")?.Attribute("date1904") is "1" or "true")
                throw TradeRemedySearchClient.Changed();
            var relationships = Relationships(ReadPart(zip, WorkbookRelationships), external: false);
            var shared = ReadPart(zip, SharedStrings, required: false).Root?
                .Elements(Sheet + "si").Select(RichText).ToArray() ?? [];
            var sheets = workbook.Root?.Element(Sheet + "sheets")?.Elements(Sheet + "sheet")
                .Where(sheet => (string?)sheet.Attribute("state") is null or "visible")
                .Select(sheet => RecognizeSheet(sheet, relationships, phase)).OfType<WorkbookSheet>().ToArray() ?? [];
            if (sheets.Length is < 1 or > 4 || !sheets.Any(sheet => sheet.Category is "anti-dumping" or "definitive"))
                throw TradeRemedySearchClient.Changed();
            var cases = sheets.SelectMany(sheet => ReadSheet(zip, sheet, shared, address, phase)).ToArray();
            if (cases.Length == 0)
                throw TradeRemedySearchClient.Changed();
            return cases.DistinctBy(row => (row.Number, row.Docket, row.Product, row.Countries, row.Instrument, row.MeasureType)).ToArray();
        }
        catch (Exception error) when (error is InvalidDataException or XmlException or IOException or ArgumentException)
        {
            throw TradeRemedySearchClient.Changed();
        }
    }

    private static WorkbookSheet? RecognizeSheet(XElement sheet, IReadOnlyDictionary<string, string> relationships, TradeRemedyPhase phase)
    {
        var category = SearchText.FoldTurkish(((string?)sheet.Attribute("name"))?.Trim() ?? "") switch
        {
            var text when phase == TradeRemedyPhase.Investigation && text.StartsWith("damping-dumping", StringComparison.Ordinal) => "anti-dumping",
            var text when phase == TradeRemedyPhase.Investigation && text.StartsWith("subvansiyon-subsidy", StringComparison.Ordinal) => "countervailing",
            var text when phase == TradeRemedyPhase.Measure && text.StartsWith("kesin onl", StringComparison.Ordinal) => "definitive",
            var text when phase == TradeRemedyPhase.Measure && text.StartsWith("gecici onl", StringComparison.Ordinal) => "provisional",
            _ => null
        };
        var reference = (string?)sheet.Attribute(Relation + "id");
        if (category is null || reference is null || !relationships.TryGetValue(reference, out var relative) ||
            !SheetTarget().IsMatch(relative))
            return null;
        return new("xl/" + relative, category);
    }

    private static IEnumerable<TradeRemedyCase> ReadSheet(ZipArchive zip, WorkbookSheet sheet, string[] shared, Uri address,
        TradeRemedyPhase phase)
    {
        var doc = ReadPart(zip, sheet.Path);
        var collection = doc.Root?.Element(Sheet + "sheetData")?.Elements(Sheet + "row").Take(1201).ToArray() ?? [];
        if (collection.Length is < 3 or > 1200 || !collection.Take(8).Any(row =>
                SearchText.FoldTurkish(ReadCell(row, "B", shared)).Contains("ticaret bakanligi", StringComparison.Ordinal)) ||
            !collection.Take(12).Any(row => SearchText.FoldTurkish(ReadCell(row, "A", shared)) == "dosya no" &&
                SearchText.FoldTurkish(ReadCell(row, "C", shared)) == "madde ismi" &&
                SearchText.FoldTurkish(ReadCell(row, "F", shared)) == "ulke"))
            throw TradeRemedySearchClient.Changed();
        var part = "xl/worksheets/_rels/" + Path.GetFileName(sheet.Path) + ".rels";
        var relations = Relationships(ReadPart(zip, part, required: false), external: true);
        var links = (doc.Root?.Element(Sheet + "hyperlinks")?.Elements(Sheet + "hyperlink") ?? [])
            .Select(link => (Cell: (string?)link.Attribute("ref"), Reference: (string?)link.Attribute(Relation + "id")))
            .Where(link => link.Cell is not null && link.Reference is not null && relations.ContainsKey(link.Reference))
            .DistinctBy(link => link.Cell, StringComparer.Ordinal)
            .ToDictionary(link => link.Cell!, link => relations[link.Reference!], StringComparer.Ordinal);

        foreach (var row in collection)
        {
            if (ReadRow(row, sheet.Category, address, shared, links, phase) is { } found)
                yield return found;
        }
    }

    private static TradeRemedyCase? ReadRow(XElement row, string category, Uri address, string[] shared,
        IReadOnlyDictionary<string, string> links, TradeRemedyPhase phase)
    {
        var reference = (string?)row.Attribute("r") ?? "";
        var docket = ReadCell(row, "A", shared);
        var product = ReadCell(row, "C", shared);
        var countries = ReadCell(row, "F", shared);
        var number = ReadCell(row, "H", shared);
        if (!Docket().IsMatch(docket) || product.Length is < 2 or > 240 || countries.Length is < 2 or > 240 ||
            !TradeRemedyDirectory.NoticeNumber().IsMatch(number) || TradeRemedyDirectory.NoticeNumber().Match(number).Length != number.Length)
            return null;
        var day = ParseDay(ReadCell(row, "I", shared));
        var issue = ReadCell(row, "J", shared);
        if (!Issue().IsMatch(issue))
            issue = "";
        TradeRemedyNotice? notice = null;
        if (day is { } listed && links.TryGetValue("H" + reference, out var target) &&
            Uri.TryCreate(target, UriKind.Absolute, out var gazette) &&
            gazette is { Scheme: "https", IsDefaultPort: true, Query.Length: 0, Fragment.Length: 0, UserInfo.Length: 0 } &&
            TradeRemedyDirectory.GazetteNotice(number, gazette) is { } linked && linked.Date == listed)
            notice = linked with { Kind = phase == TradeRemedyPhase.Measure ? "measure-notice" : "opening-notice", ListedIssue = issue.Length == 0 ? null : issue };
        var type = phase == TradeRemedyPhase.Measure
            ? Instrument(ReadCell(row, "M", shared), ReadCell(row, "L", shared))
            : category;
        return new(number, product, product, countries, type, address, notice, docket, ReadCell(row, "E", shared),
            day, issue, phase == TradeRemedyPhase.Measure ? category : null);
    }

    private static string Instrument(string primary, string fallback)
    {
        var code = primary.Length is > 0 and <= 12 ? primary : fallback;
        var subsidy = code.Contains("SK", StringComparison.Ordinal);
        var dumping = code.Contains("DK", StringComparison.Ordinal);
        return (subsidy, dumping) switch
        {
            (true, true) => "anti-dumping-and-countervailing",
            (true, false) => "countervailing",
            (false, true) => "anti-dumping",
            _ => "trade-remedy"
        };
    }

    private static DateOnly? ParseDay(string value) =>
        RegulatorPublicationMarkup.TryDay(value, out var date) ? date :
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var days) &&
        days is >= 30_000 and <= 110_000 ? Epoch.AddDays(days) : null;

    private static string ReadCell(XElement row, string column, string[] shared)
    {
        var reference = column + (string?)row.Attribute("r");
        var cell = row.Elements(Sheet + "c").FirstOrDefault(cell => (string?)cell.Attribute("r") == reference);
        if (cell is null || cell.Element(Sheet + "f") is not null)
            return "";
        var value = cell.Element(Sheet + "v")?.Value ?? "";
        var result = (string?)cell.Attribute("t") switch
        {
            "inlineStr" => RichText(cell),
            "s" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var pointer) &&
                pointer >= 0 && pointer < shared.Length => shared[pointer],
            null or "n" or "str" => value,
            _ => ""
        };
        return result.Length <= 1600 ? RegulatorPublicationMarkup.Compact(result) : "";
    }

    private static string RichText(XElement parent) => string.Concat(parent.Descendants(Sheet + "t").Select(text => text.Value));

    private static IReadOnlyDictionary<string, string> Relationships(XDocument doc, bool external) =>
        (doc.Root?.Elements(Package + "Relationship") ?? []).Where(row => ((string?)row.Attribute("TargetMode") == "External") == external)
            .Select(row => (Id: (string?)row.Attribute("Id"), Target: (string?)row.Attribute("Target")))
            .Where(row => row.Id is not null && row.Target is not null).DistinctBy(row => row.Id)
            .ToDictionary(row => row.Id!, row => row.Target!, StringComparer.Ordinal);

    private static XDocument ReadPart(ZipArchive zip, string path, bool required = true)
    {
        var entry = zip.GetEntry(path);
        if (entry is null && !required)
            return new();
        if (entry is null || entry.Length is < 0 or > MaxPart)
            throw TradeRemedySearchClient.Changed();
        using var stream = entry.Open();
        using var xml = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxPart
        });
        return XDocument.Load(xml);
    }

    private sealed record WorkbookSheet(string Path, string Category);

    [GeneratedRegex(@"\Aworksheets/sheet[1-9][0-9]{0,2}\.xml\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SheetTarget();
    [GeneratedRegex(@"\A[A-Z]{2,5}\.[0-9]{1,5}(?:\.[0-9]{1,5}){1,4}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Docket();
    [GeneratedRegex(@"\A[1-9][0-9]{4,5}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Issue();
}
