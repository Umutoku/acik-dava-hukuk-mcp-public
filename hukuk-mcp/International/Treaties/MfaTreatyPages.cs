using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static class MfaTreatyPages
{
    private const string RecordPath = "/detay.aspx?";
    private const string AttachmentPath = "files.ashx?";
    private const string SearchField = "txtBasitSearch";
    private const string SearchButton = "btnBasitAra";
    private const string SearchButtonValue = "Basit Ara";
    private const string ApprovalHeading = "Uygun Bulma Kanunu";
    private const string Ministry = "T.C. Dışişleri Bakanlığı";
    private const int MaxObservedRows = 500;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly string[] WebFormFields = ["__VIEWSTATE", "__VIEWSTATEGENERATOR", "__EVENTVALIDATION"];

    internal static bool IsRecordId(string? text) =>
        text is { Length: > 0 and <= 9 } && text[0] is >= '1' and <= '9' && text.All(char.IsAsciiDigit);

    internal static Uri RecordAddress(string id) =>
        new($"https://{OfficialBudgetHosts.ForeignMinistryTreatyDatabase}{RecordPath}{id}");

    internal static Dictionary<string, string> SearchFields(byte[] bytes, string query)
    {
        using var document = Parse(bytes);
        var form = RequireForm(document, "./");
        if (form.QuerySelector($"input#{SearchField}[name={SearchField}][type=text]") is null ||
            form.QuerySelector($"input#{SearchButton}[name={SearchButton}][type=submit]")?.GetAttribute("value") != SearchButtonValue)
            throw Changed();

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in WebFormFields)
        {
            var values = form.QuerySelectorAll($"input[name={name}][type=hidden]");
            var value = values.Length == 1 ? values[0].GetAttribute("value") : null;
            if (value is not { Length: > 0 and <= 256 * 1024 } || value.Any(char.IsControl))
                throw Changed();
            fields.Add(name, value);
        }
        fields.Add(SearchField, query);
        fields.Add(SearchButton, SearchButtonValue);
        return fields;
    }

    internal static SearchResults ParseSearch(byte[] bytes, string query, DateTimeOffset observed, int limit)
    {
        using var document = Parse(bytes);
        var form = RequireForm(document, "./");
        if (form.QuerySelector($"input#{SearchField}[name={SearchField}]")?.GetAttribute("value") != query)
            throw Changed();

        var panel = form.QuerySelector("#upPanel") ?? throw Changed();
        var grid = panel.QuerySelector("table#grdAnlasma");
        if (grid is null)
            return IsEmptyPanel(panel) ? new([], 0, false) : throw Changed();

        var links = grid.QuerySelectorAll("a.uaLink");
        if (links.Length is 0 or > MaxObservedRows)
            throw Changed();

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var records = new List<SearchDocument>(Math.Min(links.Length, limit));
        foreach (var link in links)
        {
            var href = link.GetAttribute("href");
            var id = href?.StartsWith(RecordPath, StringComparison.Ordinal) is true ? href[RecordPath.Length..] : null;
            var title = Field(link.TextContent, 500);
            if (!IsRecordId(id) || title is null || !ids.Add(id!))
                throw Changed();
            if (records.Count < limit)
                records.Add(Record(id!, title, observed, new() { ["proof"] = "official-turkish-mfa-treaty-index" }));
        }

        return new(records, ids.Count,
            grid.QuerySelectorAll("a[href]").Any(link => !link.ClassList.Contains("uaLink")));
    }

    internal static SearchDocument ParseRecord(byte[] bytes, string id, DateTimeOffset observed)
    {
        using var document = Parse(bytes);
        var form = RequireForm(document, "." + RecordPath + id);
        var headings = form.QuerySelectorAll("h3");
        if (headings.Length != 1 || headings[0].ParentElement is not { } content ||
            Field(headings[0].TextContent, 500) is not { } title)
            throw Changed();

        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["proof"] = "official-turkish-mfa-treaty-record",
            ["publisher"] = Ministry
        };
        var labels = content.Children.Where(element => element.LocalName == "b").ToArray();
        Copy("Türü:", "treatyType", labels, details, 120, required: true);
        Copy("Tipi:", "instrumentType", labels, details, 120, required: true);
        Copy("Konuları:", "reportedSubjects", labels, details, 300);
        Copy("İmza Yerleri ve Tarihleri:", "reportedSignature", labels, details, 300);
        Copy("Yürürlüğe Giriş Tarihi:", "reportedStatusNote", labels, details, 400);

        var sections = labels.SkipWhile(label => Normalize(label.TextContent) != ApprovalHeading).Skip(1)
            .TakeWhile(label => Normalize(label.TextContent) != "Onaylama Kararnamesi").ToArray();
        Copy("Sayısı:", "approvalLawNumber", sections, details, 30);
        Copy("Resmi Gazete Tarihi:", "reportedGazetteDate", sections, details, 30);
        Copy("Düstur Kaydı:", "approvalLawDustur", sections, details, 60);

        var attachmentCount = form.QuerySelectorAll("ol li a[href]").Count(IsOfficialAttachment);
        details["publisherAttachmentCount"] = attachmentCount.ToString(CultureInfo.InvariantCulture);
        return Record(id, title, observed, details, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private static bool IsOfficialAttachment(IElement element)
    {
        var href = element.GetAttribute("href");
        if (href?.StartsWith('/') is true)
            href = href[1..];
        return href?.StartsWith(AttachmentPath, StringComparison.Ordinal) is true && IsRecordId(href[AttachmentPath.Length..]);
    }

    private static bool IsEmptyPanel(IElement panel) =>
        string.IsNullOrWhiteSpace(panel.TextContent) && panel.QuerySelector("a, table, input") is null;

    private static IElement RequireForm(IDocument document, string action)
    {
        var forms = document.QuerySelectorAll("form#form1[method=post]");
        return forms.Length == 1 && forms[0].GetAttribute("action") == action ? forms[0] : throw Changed();
    }

    private static IDocument Parse(byte[] bytes) => new HtmlParser().ParseDocument(StrictUtf8.GetString(bytes));

    private static void Copy(string label, string key, IElement[] labels, Dictionary<string, string> details,
        int limit, bool required = false)
    {
        var matches = labels.Where(element => Normalize(element.TextContent) == label).Take(2).ToArray();
        var value = matches.Length == 1 ? Field(SiblingText(matches[0]), limit) : null;
        if (matches.Length > 1 || required && value is null)
            throw Changed();
        if (value is not null)
            details.Add(key, value);
    }

    private static string SiblingText(IElement label)
    {
        var text = new StringBuilder();
        for (var node = label.NextSibling; node is not null and not IElement; node = node.NextSibling)
            if (node is IText)
                text.Append(node.TextContent);
        return text.ToString();
    }

    private static string Normalize(string text) => string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string? Field(string text, int limit)
    {
        var value = Normalize(text);
        return value.Length > 0 && value.Length <= limit && !value.Any(char.IsControl) ? value : null;
    }

    private static SearchDocument Record(string id, string title, DateTimeOffset observed, Dictionary<string, string> details, string sha256 = "") =>
        new($"{MfaTreatySearchClient.Source}:{id}", MfaTreatySearchClient.Source, title, RecordAddress(id).AbsoluteUri,
            Ministry, "", id, "", observed, Sha256: sha256) { Details = details };

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.MfaTreatyResponse));

    internal sealed record SearchResults(IReadOnlyList<SearchDocument> Documents, int ObservedCount, bool HasPublisherPaging);
}
