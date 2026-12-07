using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class RightsBarDecisions
{
    internal const string IndexPath = "/disiplin-kararlari";
    internal const string Index = "https://" + OfficialBudgetHosts.Tbb + IndexPath;
    private const string Table = "section.discipline-page table.od-tbl";
    private const string ListCount = "section.discipline-page #dkCount";
    private const string EmptyList = "section.discipline-page .dk-empty";
    private const string RowMetadata = "td.dk-tek";
    private const string CaseNumber = "Esas No";
    private const string DecisionNumber = "Karar No";

    internal static HttpRequestMessage Request(SearchRequest input, bool exact)
    {
        var sameYear = SearchRequest.TryDate(input.Filters.From, out var from) &&
            SearchRequest.TryDate(input.Filters.To, out var to) && from.Year == to.Year;
        var year = exact ? input.Query[..4] : sameYear ? from.Year.ToString(CultureInfo.InvariantCulture) : "0";
        return new(HttpMethod.Get,
            $"{Index}?arama={Uri.EscapeDataString(input.Query)}&yil={year}&page={input.Page.ToString(CultureInfo.InvariantCulture)}");
    }

    internal static RightsDecisionDirectory Read(byte[] bytes, Uri address)
    {
        using var html = Parse(bytes);
        var rawCount = html.QuerySelector(ListCount)?.TextContent.Trim();
        if (rawCount is null && html.QuerySelector(EmptyList) is not null)
            return new([], 0, false);
        var count = Regex.Match(rawCount ?? "", @"\A(?<number>[0-9]{1,8})\s+karar\z", RegexOptions.CultureInvariant);
        if (!count.Success || !int.TryParse(count.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var total))
            throw RightsDecisionSearchClient.Changed();

        var table = html.QuerySelector(Table);
        if (table is null)
            return total == 0 ? new([], 0, false) : throw RightsDecisionSearchClient.Changed();
        var rows = table.QuerySelectorAll("tbody tr");
        if (rows.Length > RightsDecisionSearchClient.PageSize || rows.Length > total)
            throw RightsDecisionSearchClient.Changed();

        var items = rows.Select(row => ReadRow(row, address)).Where(row => row is not null)
            .Cast<RightsDecisionRow>().ToArray();
        if (rows.Length > 0 && items.Length == 0)
            throw RightsDecisionSearchClient.Changed();
        return new(items, total, items.Length != rows.Length);
    }

    internal static string Verify(RightsDecisionRow row, byte[] bytes, CancellationToken token)
    {
        using var html = Parse(bytes);
        var article = html.QuerySelector("article.dk-doc");
        var heading = article?.QuerySelector("#dkDocBaslik")?.TextContent ?? "";
        var meta = article?.QuerySelector(".dk-doc-meta");
        var body = article?.QuerySelector(".dk-doc-metin");
        if (!SearchText.FoldTurkish(heading).StartsWith(SearchText.FoldTurkish(RightsDecisionSearchClient.TbbPublisher),
                StringComparison.Ordinal) || meta is null || body is null || Number(meta, DecisionNumber) != row.DecisionNumber ||
            Number(meta, CaseNumber) != row.BasisNumber || !TryDate(meta, out var date) || date != row.Date)
            throw RightsDecisionSearchClient.Changed();

        var text = DocumentText.Html(Encoding.UTF8.GetBytes(body.OuterHtml), token);
        return text.Length > 0 ? text : throw RightsDecisionSearchClient.Changed();
    }

    internal static bool IsDocumentPath(string path) => DocumentPath().IsMatch(path);

    private static RightsDecisionRow? ReadRow(IElement row, Uri index)
    {
        var meta = row.QuerySelector(RowMetadata);
        var link = row.QuerySelector("td.dk-konu a.dk-btn[href]")?.GetAttribute("href");
        if (meta is null || link is null || !Uri.TryCreate(index, link, out var address) ||
            address is not { Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 } ||
            address.IdnHost != OfficialBudgetHosts.Tbb || !IsDocumentPath(address.AbsolutePath))
            return null;

        var decision = Number(meta, DecisionNumber);
        var basis = Number(meta, CaseNumber);
        var title = row.QuerySelector("td.dk-konu > span")?.TextContent.Trim();
        return decision.Length > 0 && basis.Length > 0 && !string.IsNullOrWhiteSpace(title) && TryDate(meta, out var date)
            ? new(decision, decision, basis, date, "", title, address) : null;
    }

    private static string Number(IElement parent, string label)
    {
        var element = parent.Children.FirstOrDefault(child => child.QuerySelector("b")?.TextContent.Trim() == label + ":");
        var text = element?.TextContent.Trim();
        var number = text is not null && text.StartsWith(label + ":", StringComparison.Ordinal) ? text[(label.Length + 1)..].Trim() : "";
        return RightsDecisionSearchClient.Reference().IsMatch(number) ? number : "";
    }

    private static bool TryDate(IElement parent, out DateOnly date) =>
        SearchRequest.TryDate(parent.QuerySelector("time[datetime]")?.GetAttribute("datetime"), out date);

    private static IDocument Parse(byte[] bytes)
    {
        try { return new HtmlParser().ParseDocument(new UTF8Encoding(false, true).GetString(bytes)); }
        catch (DecoderFallbackException) { throw RightsDecisionSearchClient.Changed(); }
    }

    [GeneratedRegex(@"\A/disiplin-kararlari/[1-9][0-9]{0,9}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentPath();
}
