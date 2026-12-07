using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using static AcikDava.HukukMcp.BoardDecisionRoutes;

namespace AcikDava.HukukMcp;

internal static partial class BoardBroadcastDecisionIndex
{
    internal const string MeetingField = "toplanti no";
    internal const string DateField = "toplanti tarihi";
    internal const string NumberField = "karar no";
    internal const string PortalPageParameter = "page";
    internal const string DecisionKindInput = "KararTip";
    internal const string DecisionInput = "KararNo";
    internal const string MeetingInput = "ToplantiNo";
    internal const string TitleInput = "KararKonu";
    internal const string TextInput = "KararMetin";
    internal const string FromInput = "ToplantiBaslangic";
    internal const string ToInput = "ToplantiBitis";
    private const string Publication = "article#content";
    private const string Directory = ".kararlar-article-asagi-kismi";

    internal static BoardDecisionIndex Read(byte[] bytes, Uri index, string series)
    {
        using var document = RegulatorPublicationMarkup.Parse(bytes);
        var content = document.QuerySelector(Publication) ?? throw BoardDecisionSearchClient.Changed();
        return series == RtukDecision ? ReadDecisions(content, index) : ReadPrinciples(content, index);
    }

    private static BoardDecisionIndex ReadDecisions(IElement content, Uri index)
    {
        var directory = content.QuerySelector(Directory) ?? throw BoardDecisionSearchClient.Changed();
        var rows = new List<BoardDecisionEntry>();
        foreach (var header in directory.QuerySelectorAll(".kararlar-header-p-kirmizi"))
        {
            var anchor = header.ParentElement?.ParentElement?.QuerySelector("p.kararlar-p-sade a[href]");
            var title = Flat(anchor);
            var meeting = Field(header.Children, MeetingField);
            var date = IsoDate(Field(header.Children, DateField));
            var number = Field(header.Children, NumberField);
            var url = anchor is null ? null : Attachment(index, anchor, RtukDecision);
            if (url is null || title.Length is 0 or > 4000 || !MeetingNumber().IsMatch(meeting) ||
                !DecisionNumber().IsMatch(number) || date.Length == 0)
                throw BoardDecisionSearchClient.Changed();

            rows.Add(new(url, $"{meeting}/{number}", title, number, date, meeting));
        }

        if (rows.Count > 60 || rows.Select(row => row.Document).Distinct().Count() != rows.Count)
            throw BoardDecisionSearchClient.Changed();
        var hasMore = directory.QuerySelector(".pagination a[rel='next']") is not null;
        return new(rows, hasMore);
    }

    private static BoardDecisionIndex ReadPrinciples(IElement content, Uri index)
    {
        var heading = Flat(content.QuerySelector("h3.block-header-heading"));
        if (SearchText.FoldTurkish(heading) != "ust kurul ilke kararlari")
            throw BoardDecisionSearchClient.Changed();
        var rows = new List<BoardDecisionEntry>();
        foreach (var anchor in content.QuerySelectorAll("h3.list-heading a[href]"))
        {
            var title = Flat(anchor);
            var url = Attachment(index, anchor, RtukPrinciple);
            if (url is null || title.Length is 0 or > 1000)
                throw BoardDecisionSearchClient.Changed();

            rows.Add(new(url, url.Segments[^1], title));
        }
        if (rows.Count is 0 or > 30 || rows.Select(row => row.Document).Distinct().Count() != rows.Count)
            throw BoardDecisionSearchClient.Changed();
        return new(rows);
    }

    internal static string Field(IEnumerable<IElement> row, string label)
    {
        foreach (var cell in row)
        {
            var title = cell.FirstElementChild;
            var labelText = Flat(title).TrimEnd(':', ' ');
            if (title is not null && SearchText.FoldTurkish(labelText) == label)
                return Flat(cell)[Flat(title).Length..].Trim();
        }
        return "";
    }

    internal static string IsoDate(string raw) => RegulatorPublicationMarkup.TryDay(raw, out var date)
        ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

    internal static string Flat(IElement? item) => RegulatorPublicationMarkup.Compact(item?.TextContent ?? "");

    [GeneratedRegex(@"\A[0-9]{4}/[0-9]{1,4}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex MeetingNumber();

    [GeneratedRegex(@"\A[1-9][0-9]{0,3}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionNumber();
}
