using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class SgkCircularDirectory
{
    internal const string Scope = "sgk-kaysis-circular-directory";
    private const string DirectoryTitle = "kurum genelgeleri";
    private const string PublisherTitle = "sosyal guvenlik kurumu baskanligi mevzuati listesi";

    internal static LaborPublication[] Read(Uri index, byte[] bytes)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        if (html.QuerySelector("div.well.h3.alignCenter") is not { } publisher ||
            LaborPublicationEvidence.Normalize(publisher.TextContent) != PublisherTitle ||
            html.QuerySelector("form#ListeForm") is not { } form ||
            !string.Equals(form.GetAttribute("action"), index.AbsolutePath, StringComparison.Ordinal))
            throw LaborStandardsSearchClient.Changed();

        var panels = html.QuerySelectorAll("div.panel[data-id]")
            .Where(panel => HasDirectoryTitle(panel.QuerySelector("h3.panel-title")))
            .ToArray();
        if (panels is not [var directory] || directory.QuerySelector("h3.panel-title span.badge") is not { } badge ||
            !int.TryParse(badge.TextContent.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var total) ||
            total is < 0 or > 2000)
            throw LaborStandardsSearchClient.Changed();

        var rows = directory.QuerySelectorAll("table > tbody > tr.trMain");
        var records = rows.Select(row => ReadCircular(index, row)).ToArray();
        if (records.Length != total || records.DistinctBy(row => row.Key).Count() != total)
            throw LaborStandardsSearchClient.Changed();
        return records;
    }

    private static bool HasDirectoryTitle(IElement? heading)
    {
        if (heading is null)
            return false;
        var text = string.Concat(heading.ChildNodes.Where(node => node.NodeType == NodeType.Text).Select(node => node.TextContent));
        return LaborPublicationEvidence.Normalize(text) == DirectoryTitle;
    }

    private static LaborPublication ReadCircular(Uri index, IElement row)
    {
        var section = row.QuerySelector("div.col-md-8 b");
        var anchors = section?.QuerySelectorAll("a[href]") ?? throw LaborStandardsSearchClient.Changed();
        var titles = anchors.Where(anchor => anchor.QuerySelector("span.badge") is null &&
            !string.IsNullOrWhiteSpace(anchor.TextContent)).ToArray();
        if (titles is not [var titleAnchor] ||
            RegulatorPublicationMarkup.SameHostAddress(index, titleAnchor, RecordPath()) is not { } address)
            throw LaborStandardsSearchClient.Changed();

        var title = RegulatorPublicationMarkup.Compact(titleAnchor.TextContent);
        if (title.Length is < 1 or > 1000)
            throw LaborStandardsSearchClient.Changed();

        var id = RecordPath().Match(address.AbsolutePath).Groups["id"].Value;
        var numberAnchors = anchors.Where(anchor => anchor.QuerySelector("span.badge") is not null).ToArray();
        var number = "";
        if (numberAnchors is [var numberAnchor] &&
            RegulatorPublicationMarkup.SameHostAddress(index, numberAnchor, RecordPath()) == address)
            number = RegulatorPublicationMarkup.Compact(numberAnchor.TextContent);
        else if (numberAnchors.Length != 0)
            throw LaborStandardsSearchClient.Changed();
        if (number.Length > 80)
            throw LaborStandardsSearchClient.Changed();
        return new("kaysis-" + id, LaborPublication.Circular, title, address, number, Index: index);
    }

    [GeneratedRegex(@"\A/Home/Goster/(?<id>[1-9][0-9]{0,9})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RecordPath();
}
