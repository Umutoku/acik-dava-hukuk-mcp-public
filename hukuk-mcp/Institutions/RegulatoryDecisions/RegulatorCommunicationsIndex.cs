using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class RegulatorCommunicationsIndex
{
    internal const string Index = "https://" + OfficialBudgetHosts.CommunicationsAuthority + "/kurul-kararlari";
    internal const int PageSize = 10;

    internal static IReadOnlyList<RegulatorDecisionRow> Read(byte[] bytes, Uri index)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        if (!html.QuerySelectorAll("h1").Any(heading => heading.TextContent.Trim() == "Kurul Kararları"))
            throw RegulatorDecisionSearchClient.Changed();

        var decisions = new List<RegulatorDecisionRow>();
        foreach (var label in html.QuerySelectorAll("main span"))
        {
            if (label.TextContent.Trim() != "Karar tarihi ve no")
                continue;
            if (label.ParentElement?.ParentElement?.ParentElement is not { } card ||
                card.QuerySelector("h3") is not { } titleElement ||
                label.NextElementSibling is not { } value)
                throw RegulatorDecisionSearchClient.Changed();

            var fields = Row().Match(RegulatorPublicationMarkup.Compact(value.TextContent));
            if (!fields.Success || !RegulatorPublicationMarkup.TryDay(fields.Groups["date"].Value, out var date))
                throw RegulatorDecisionSearchClient.Changed();
            var title = RegulatorPublicationMarkup.Compact(titleElement.TextContent);
            var address = card.QuerySelectorAll("a[href]").Select(anchor =>
                RegulatorPublicationMarkup.SameHostAddress(index, anchor, DocumentPath())).OfType<Uri>()
                .Distinct().Take(2).ToArray();
            if (title.Length is < 2 or > 440 || address.Length != 1)
                continue;

            var publishText = Field(card, "Yayım Tarihi");
            var publication = RegulatorPublicationMarkup.TryDay(publishText, out var parsed) ? parsed : (DateOnly?)null;
            var number = fields.Groups["number"].Value;
            decisions.Add(new(number, date, title, address[0], publication, Field(card, "İlgili Daire")));
        }
        if (decisions.Count is < 1 or > PageSize)
            throw RegulatorDecisionSearchClient.Changed();
        return decisions;
    }

    private static string Field(IElement card, string label)
    {
        var heading = card.QuerySelectorAll("span").FirstOrDefault(span => span.TextContent.Trim() == label);
        return RegulatorPublicationMarkup.Compact(heading?.NextElementSibling?.TextContent ?? "");
    }

    [GeneratedRegex(@"\A(?:/s3/web-btk-site|/uploads/boarddecisions)/(?:[^/]{1,160}/){1,6}[^/]{1,180}\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentPath();

    [GeneratedRegex(@"\A(?<date>[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})\s*[-–—]\s*(?<number>[12][0-9]{3}/[A-Zİ0-9]{1,3}-[A-Zİ0-9]{1,8}/[1-9][0-9]{0,5})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Row();
}
