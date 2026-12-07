using System.Text.RegularExpressions;
using AngleSharp.Dom;
using static AcikDava.HukukMcp.BoardDecisionRoutes;

namespace AcikDava.HukukMcp;

internal static partial class BoardJudicialDecisionIndex
{
    private const string Content = ".icsayfa .icmetinalan";
    private const string ContentHeading = ".icbaslik";
    private const string ContentGrid = ".icicerik table";

    internal static BoardDecisionIndex Read(byte[] bytes, Uri index, string series)
    {
        using var document = RegulatorPublicationMarkup.Parse(bytes);
        var content = document.QuerySelector(Content) ?? throw BoardDecisionSearchClient.Changed();
        var heading = Flat(content.QuerySelector(ContentHeading));
        var discipline = series == HskDiscipline;
        var expected = discipline ? "disiplin kararlari" : "yargi etigi ile ilgili genel kurul kararlari";
        if (!SearchText.FoldTurkish(heading).StartsWith(expected, StringComparison.Ordinal))
            throw BoardDecisionSearchClient.Changed();

        var grid = content.QuerySelector(ContentGrid) ?? throw BoardDecisionSearchClient.Changed();
        var entries = discipline ? ReadDiscipline(grid, index) : ReadEthics(grid, index);
        if (entries.Count is 0 or > 80 || entries.Select(row => row.Document).Distinct().Count() != entries.Count)
            throw BoardDecisionSearchClient.Changed();
        return new(entries);
    }

    private static List<BoardDecisionEntry> ReadDiscipline(IElement grid, Uri index)
    {
        var rows = new List<BoardDecisionEntry>();
        var category = string.Empty;
        foreach (var tableRow in grid.QuerySelectorAll("tr"))
        {
            if (tableRow.FirstElementChild is { } label && label.GetAttribute("rowspan") == "2")
                category = Flat(label);

            foreach (var anchor in tableRow.QuerySelectorAll("td a[href]"))
            {
                var item = Flat(anchor);
                if (item.Length == 0)
                    continue; // The publisher repeats each attachment link as an icon and a labelled link.
                var target = Attachment(index, anchor, HskDiscipline);
                if (target is null || category.Length is 0 or > 160 || !DisciplineLabel().IsMatch(item))
                    throw BoardDecisionSearchClient.Changed();
                var article = DisciplineArticle().Match(SearchText.FoldTurkish(category)).Groups["article"].Value;
                var key = article.Length == 0 ? $"ceza-tayini-{item}" : $"{article}-{item}";
                rows.Add(new(target, key, $"{category} · {item}", ArchiveLabel: item, ArchiveCategory: category));
            }
        }
        return rows;
    }

    private static List<BoardDecisionEntry> ReadEthics(IElement grid, Uri index)
    {
        var rows = new List<BoardDecisionEntry>();
        foreach (var anchor in grid.QuerySelectorAll("a[href]"))
        {
            var label = Flat(anchor);
            if (label.Length == 0)
                continue;
            var target = Attachment(index, anchor, HskEthics);
            if (target is null || !EthicsLabel().IsMatch(label))
                throw BoardDecisionSearchClient.Changed();
            rows.Add(new(target, label, $"Yargı Etiği · {label}", ArchiveLabel: label));
        }
        return rows;
    }

    private static string Flat(IElement? value) => RegulatorPublicationMarkup.Compact(value?.TextContent ?? "");

    [GeneratedRegex(@"\A(?:[A-Z]|son)?-?[0-9]{0,2}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DisciplineLabel();

    [GeneratedRegex(@"\bmadde\s+(?<article>[0-9]{2,3})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DisciplineArticle();

    [GeneratedRegex(@"\Akarar-[1-9][0-9]{0,2}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EthicsLabel();
}
