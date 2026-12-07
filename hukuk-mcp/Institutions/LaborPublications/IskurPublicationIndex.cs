using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class IskurPublicationIndex
{
    private const string Section = ".contentAreaForPages";
    private const string SectionTitle = "aktif isgucu hizmetlerine iliskin mevzuat";
    private const string Circular = "genelge";
    private const string Regulation = "yonetmelik";

    internal static LaborPublication[] Read(Uri index, byte[] bytes)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var content = page.QuerySelector(Section);
        var heading = content?.Children.FirstOrDefault(element => element.LocalName == "p" &&
            SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(element.TextContent)) == SectionTitle);
        if (heading?.NextElementSibling is not { LocalName: "ul" } list)
            throw LaborStandardsSearchClient.Changed();

        var rows = list.QuerySelectorAll("li a[href]").Select(anchor => ReadRow(index, anchor))
            .Where(row => row is not null).Cast<LaborPublication>().DistinctBy(row => row.Address).ToArray();
        return rows.Length is > 0 and <= 100 ? rows : throw LaborStandardsSearchClient.Changed();
    }

    private static LaborPublication? ReadRow(Uri index, IElement anchor)
    {
        var title = RegulatorPublicationMarkup.Compact(anchor.TextContent);
        var folded = SearchText.FoldTurkish(title);
        var kind = folded.EndsWith(Circular, StringComparison.Ordinal) ? LaborPublication.Circular :
            folded.EndsWith(Regulation, StringComparison.Ordinal) ? LaborPublication.Regulation : null;
        if (kind is null || title.Length is < 5 or > 500 ||
            RegulatorPublicationMarkup.SameHostAddress(index, anchor, DocumentPath()) is not { } url)
            return null;
        var number = url.AbsolutePath == LaborPublicationAddresses.IskurCurrentCircularPath
            ? LaborPublicationAddresses.IskurCurrentCircularNumber : "";
        return new(url.Segments[2].TrimEnd('/'), kind, title, url, number, Index: index);
    }

    [GeneratedRegex(@"\A/medya/[a-z0-9]{8}/[\p{L}\p{M}\p{N}_ .()\-]{1,300}\.(?:pdf|docx)\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentPath();
}
