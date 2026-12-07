using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class RegulatorBankingIndex
{
    internal const string Gazette = "https://" + OfficialBudgetHosts.BankingAuthority + "/Mevzuat/Liste/55";
    internal const string Institution = "https://" + OfficialBudgetHosts.BankingAuthority + "/Mevzuat/Liste/56";

    internal static IReadOnlyList<RegulatorDecisionRow> Read(byte[] bytes, Uri index)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var expected = index.AbsoluteUri == Gazette ? "resmi gazetede yayimlanan kurul kararlari" :
            "resmi gazetede yayimlanmayan kurul kararlari";
        if (!html.QuerySelectorAll("h2").Any(heading =>
            SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(heading.TextContent)) == expected))
            throw RegulatorDecisionSearchClient.Changed();

        var decisions = new List<RegulatorDecisionRow>();
        foreach (var anchor in html.QuerySelectorAll("a.mevzuatBaslik[href]"))
        {
            var address = RegulatorPublicationMarkup.SameHostAddress(index, anchor, DocumentPath());
            if (address is null)
                continue;
            var match = Row().Match(RegulatorPublicationMarkup.Compact(anchor.TextContent));
            if (!match.Success || !RegulatorPublicationMarkup.TryDay(match.Groups["date"].Value, out var date))
                continue;
            decisions.Add(new(match.Groups["number"].Value, date, match.Groups["title"].Value, address));
        }
        if (decisions.Count == 0)
            throw RegulatorDecisionSearchClient.Changed();
        return decisions.DistinctBy(record => (record.Number, record.Date, record.Document)).ToArray();
    }

    [GeneratedRegex(@"\A/Mevzuat/DokumanGetir/[1-9][0-9]{0,8}\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentPath();

    [GeneratedRegex(@"\A\(\s*(?<date>[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})\s*[-–—]\s*(?<number>[1-9][0-9]{0,7})\s*\)\s*(?<title>.{1,440})\z",
        RegexOptions.CultureInvariant, 150)]
    private static partial Regex Row();
}
