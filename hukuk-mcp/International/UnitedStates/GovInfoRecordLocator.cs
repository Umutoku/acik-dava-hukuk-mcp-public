using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial record GovInfoRecordLocator(string Package, string Granule, string DateIssued, string FirstPage,
    string Section, GovInfoBillStatusId? Bill)
{
    private const string Origin = "https://" + OfficialBudgetHosts.GovInfo;
    internal Uri MetadataAddress => new($"{Origin}/metadata/pkg/{Package}/mods.xml");
    internal Uri DetailsAddress => new($"{Origin}/app/details/{Package}/{Granule}");

    internal static GovInfoRecordLocator? Parse(string query)
    {
        if (!query.StartsWith("CREC-", StringComparison.OrdinalIgnoreCase))
            return null;
        var parts = query.Split('|', StringSplitOptions.TrimEntries);
        var match = Pattern().Match(parts[0].ToUpperInvariant());
        var day = match.Groups["day"].Value;
        if (parts.Length > 2 || !query.All(char.IsAscii) || !match.Success ||
            !SearchRequest.TryDate(day, out var date) || date.Year < 1994)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.GovInfoPublicationQuery));

        var package = $"CREC-{day}";
        var page = match.Groups["page"].Value;
        var section = page[0] switch { 'H' => "House", 'S' => "Senate", 'E' => "Extensions of Remarks", _ => "Daily Digest" };
        var granule = $"{package}-pt{match.Groups["part"].Value}-Pg{page}{match.Groups["suffix"].Value}";
        return new(package, granule, day, page, section, parts.Length == 2 ? GovInfoBillStatusId.Parse(parts[1]) : null);
    }

    [GeneratedRegex(@"\ACREC-(?<day>[0-9]{4}-[0-9]{2}-[0-9]{2})-PT(?<part>[1-9][0-9]?)-PG(?<page>[HSED][1-9][0-9]{0,5})(?<suffix>-[1-9][0-9]{0,2})?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();
}
