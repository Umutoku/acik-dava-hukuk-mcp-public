using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static class ParliamentRecords
{
    private const string Parliament = LegislativeSources.Parliament;
    private const string BillPath = "/Yasama/KanunTeklifi/";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal const int PageSize = 10;

    internal static SearchPage ReadPage(byte[] bytes, SearchRequest input, TimeProvider clock)
    {
        var minutes = input.Source == "tbmm-tutanak";
        var committee = input.Source == LegislativeSources.Committee;
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            var total = root.GetProperty("recordsFiltered").GetInt32();
            var rows = root.GetProperty("data");
            if (total == 0 && rows.ValueKind == JsonValueKind.String && rows.GetString() == "")
                return new SearchPage([], 0, PageSize, SearchScope: input.Source);
            if (rows.GetArrayLength() > PageSize || total < rows.GetArrayLength())
                throw Changed();
            var documents = rows.EnumerateArray().Select(row => committee ? CommitteeReports.Read(row, input.Filters.Period, clock.GetUtcNow()) :
                minutes ? Minute(row, clock) : Bill(row, clock)).ToArray();
            return new SearchPage(documents, total, PageSize, SearchScope: input.Source);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Changed();
        }
    }

    internal static SearchDocument Bill(JsonElement row, TimeProvider clock)
    {
        using var fragment = new HtmlParser().ParseDocument(Field(row, "onergeninOzeti"));
        var link = fragment.QuerySelector("a[href^='/Yasama/KanunTeklifi/']")?.GetAttribute("href") ?? "";
        var marker = fragment.QuerySelector(".onerge-ozeti .line");
        if (!link.StartsWith(BillPath, StringComparison.Ordinal) || !Guid.TryParseExact(link.AsSpan(BillPath.Length), "D", out var id))
            throw Changed();
        var docket = Field(row, "esasNo");
        var identifier = id.ToString("D");
        return Record("tbmm-teklif", identifier, SegmentAfter(marker) is { Length: > 0 } title ? title : $"Kanun teklifi {docket}",
            Parliament + link, docket, Date(Field(row, "baskanligaGelisTarihi"), "d/M/yyyy"), new()
            {
                ["periodAndYear"] = Field(row, "donemiVeYasamaYili")
            }, clock) with
        {
            NextAction = ResearchToolHandoff.ForSearch(new(LegislativeSources.Rationale, identifier, 1, new()),
                "official-document-excerpt")
        };
    }

    internal static SearchDocument Minute(JsonElement row, TimeProvider clock)
    {
        var period = Field(row, "donemVeYasamaYili");
        var session = Field(row, "birlesimNo");
        if (!Guid.TryParseExact(Field(row, "tutanakId"), "D", out var id) ||
            !int.TryParse(Field(row, "sayfa"), NumberStyles.None, CultureInfo.InvariantCulture, out var page) || page <= 0)
            throw Changed();
        var date = Date(Field(row, "tarih"), "d MMMM yyyy dddd");
        using var fragment = new HtmlParser().ParseDocument(Field(row, "onizleme"));
        var preview = Clean(fragment.Body?.TextContent);
        return Record("tbmm-tutanak", $"{id:D}:{page}", $"Genel Kurul tutanağı · {period} · birleşim {session} · s. {page}",
            FormattableString.Invariant($"{Parliament}/Tutanaklar/Tutanak?Id={id:D}&BaslangicSayfa={page}&BitisSayfa={page}"),
            session, date, new() { ["periodAndYear"] = period, ["page"] = page.ToString(CultureInfo.InvariantCulture), ["excerpt"] = preview }, clock);
    }

    internal static SearchDocument Record(string source, string id, string title, string url, string docket, string date,
        Dictionary<string, string> details, TimeProvider clock) =>
        new SearchDocument($"{source}:{id}", source, title, url, "", docket, "", date, clock.GetUtcNow()) { Details = details };

    internal static string Clean(string? text) => Regex.Replace(text ?? "", @"\s+", " ").Trim();
    private static string SegmentAfter(IElement? marker) => Clean(marker?.NextSibling is IText text ? text.Data : null);
    private static string Field(JsonElement row, string key) => row.GetProperty(key).GetString() ?? "";
    internal static string Date(string text, string format) =>
        DateOnly.TryParseExact(Clean(text), format, Turkish, DateTimeStyles.AllowWhiteSpaces, out var date) ?
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
    internal static ResearchFailure Changed() => new("source-changed", "Resmî yasama kaynağı beklenen künye biçimini döndürmedi.");
}
