using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class IloTurkeyMinistryRecords
{
    internal const string Scope = "official-turkey-ministry-ilo-in-force-list";
    internal static readonly Uri Address = new("https://" + OfficialBudgetHosts.LabourMinistry +
        "/diabgm/en/foreign-relations/uluslararasi-kuruluslar/");
    private const string Publisher = "T.C. Çalışma ve Sosyal Güvenlik Bakanlığı";
    private const string Country = "Türkiye";
    private const string Heading = "ILO Conventions Ratified by Türkiye";
    private const string AuthorityStatus = "in-force-as-listed-by-ministry";
    private static readonly string[] Headings = ["Convention No", "Title of the Convention"];

    internal static bool ValidIdentity(string identity) => QueryIdentity().IsMatch(identity);

    internal static TreatyStatusLocator Locate(string source, string identity) => new(source, identity, Country, Address);

    internal static SearchDocument? Read(byte[] bytes, TreatyStatusLocator locator, DateTimeOffset retrievedAt)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var section = page.QuerySelectorAll("h5.accordion-title")
            .Where(node => TreatyStatusRecords.Text(node) == Heading).Take(2).ToArray();
        if (section is not [var heading] || heading.Closest("[data-accordion]") is not { } accordion)
            throw TreatyStatusRecords.Changed();
        var contents = accordion.Children.Where(node => node.HasAttribute("data-content")).Take(2).ToArray();
        if (contents is not [var content])
            throw TreatyStatusRecords.Changed();

        var (ratified, inForce) = Counts(content);
        var tables = content.QuerySelectorAll("table").Select(table => Rows(table).ToArray())
            .Where(rows => rows.Length != 0 && Cells(rows[0]).Select(TreatyStatusRecords.Text).SequenceEqual(Headings))
            .Take(2).ToArray();
        if (tables is not [var tableRows])
            throw TreatyStatusRecords.Changed();
        var records = ReadRows(tableRows.Skip(1));
        if (records.Count != inForce)
            throw TreatyStatusRecords.Changed();
        if (!records.TryGetValue(locator.Identity, out var record))
            return null;

        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["proof"] = Scope,
            ["documentKind"] = "treaty-participant-status",
            ["country"] = Country,
            ["countryCode"] = "TUR",
            ["conventionNumber"] = locator.Identity,
            ["publishedStatus"] = AuthorityStatus,
            ["publishedRatifiedCount"] = ratified.ToString(CultureInfo.InvariantCulture),
            ["publishedInForceCount"] = inForce.ToString(CultureInfo.InvariantCulture),
            ["scopeNote"] = ResearchMessages.Get(ResearchMessages.IloTurkeyMinistryScope)
        };
        if (record.Pdf is { } pdf)
            details["publisherDocumentUrl"] = pdf.AbsoluteUri;
        return new($"{locator.Source}:{locator.Identity}:TUR", locator.Source, record.Title, locator.Address.AbsoluteUri,
            Publisher, locator.Identity, "", "", retrievedAt)
        { Details = details };
    }

    private static (int Ratified, int InForce) Counts(IElement content)
    {
        var statements = content.QuerySelectorAll("p").Select(TreatyStatusRecords.Text)
            .Select(text => CountsPattern().Match(text)).Where(match => match.Success).Take(2).ToArray();
        if (statements is not [var statement] ||
            !int.TryParse(statement.Groups["ratified"].Value, CultureInfo.InvariantCulture, out var ratified) ||
            !int.TryParse(statement.Groups["inForce"].Value, CultureInfo.InvariantCulture, out var inForce) ||
            inForce is < 1 or > 999 || inForce > ratified)
            throw TreatyStatusRecords.Changed();
        return (ratified, inForce);
    }

    private static Dictionary<string, Convention> ReadRows(IEnumerable<IElement> rows)
    {
        var records = new Dictionary<string, Convention>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (Cells(row) is not [var numberCell, var titleCell])
                throw TreatyStatusRecords.Changed();
            var publishedNumber = TreatyStatusRecords.Text(numberCell);
            var title = TreatyStatusRecords.Text(titleCell);
            if (publishedNumber.Length == 0 && title.Length == 0)
                continue;

            var label = PublishedIdentity().Match(publishedNumber);
            if (!label.Success || title.Length is < 1 or > 600)
                throw TreatyStatusRecords.Changed();
            var number = label.Groups["number"].Value;
            var identity = "C" + number.PadLeft(3, '0');
            var pdf = PublishedPdf(titleCell, number);
            if (!records.TryAdd(identity, new(title, pdf)))
                throw TreatyStatusRecords.Changed();
        }
        return records;
    }

    private static Uri? PublishedPdf(IElement cell, string number)
    {
        if (cell.QuerySelectorAll("a").Take(2).ToArray() is not [var anchor] ||
            RegulatorPublicationMarkup.SameHostAddress(Address, anchor, PdfPath()) is not { } address)
            return null;
        var file = Path.GetFileName(Uri.UnescapeDataString(address.AbsolutePath));
        return file.StartsWith("c" + number + "_", StringComparison.OrdinalIgnoreCase) ? address : null;
    }

    private static IEnumerable<IElement> Rows(IElement table) =>
        table.QuerySelectorAll("tr").Where(row => row.Closest("table") == table);

    private static IElement[] Cells(IElement row) =>
        row.Children.Where(cell => cell.LocalName is "th" or "td").ToArray();

    [GeneratedRegex(@"\AC(?:00[1-9]|0[1-9][0-9]|[1-9][0-9]{2})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex QueryIdentity();

    [GeneratedRegex(@"\AC ?(?<number>[1-9][0-9]{0,2})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PublishedIdentity();

    [GeneratedRegex(@"Türkiye has ratified and transposed (?<ratified>[1-9][0-9]{0,2}) Conventions, [^.]+\. Listed hereinbelow, (?<inForce>[1-9][0-9]{0,2}) of these conventions are currently in place\.",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CountsPattern();

    [GeneratedRegex(@"\A/medias/[0-9]+/[^/]+\.pdf\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PdfPath();

    private sealed record Convention(string Title, Uri? Pdf);
}
