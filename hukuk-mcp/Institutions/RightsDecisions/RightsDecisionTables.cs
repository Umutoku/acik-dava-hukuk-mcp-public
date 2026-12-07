using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class RightsDecisionTables
{
    internal const string KdkIndexPath = "/Arama/Index";
    internal const string KdkPostPath = "/Arama/IndexPaging";
    internal const string KdkDownloadPath = "/Arama/Download";
    internal const string KdkIndex = "https://" + OfficialBudgetHosts.Kdk + KdkIndexPath;
    internal const string TihekIndexPath = "/kategori/pages/kararlar";
    internal const string TihekPostPath = "/dinamik/ajax_kararlar.php";
    internal const string TihekPdfPath = "/public/images/kararlar/";
    internal const string TihekIndex = "https://" + OfficialBudgetHosts.Tihek + TihekIndexPath;
    private const string TihekLanguage = "?lang=0";
    private const string Start = "start";
    private const string Length = "length";
    private const string Draw = "draw";
    private static readonly string[] KdkColumns =
        ["sikayeT_NO", "karaR_TARIH", "karaR_TURU", "evraK_KONU", "sikayeT_EDILEN_KURUM", "evraK_ID"];

    internal static HttpRequestMessage Request(SearchRequest input, bool exact)
    {
        var kdk = input.Source == RightsDecisionSearchClient.Kdk;
        var (host, path, index) = kdk
            ? (OfficialBudgetHosts.Kdk, KdkPostPath, KdkIndex)
            : (OfficialBudgetHosts.Tihek, TihekPostPath + TihekLanguage, TihekIndex);
        var fields = new Dictionary<string, string>
        {
            [Draw] = "1",
            [Start] = ((input.Page - 1) * RightsDecisionSearchClient.PageSize).ToString(CultureInfo.InvariantCulture),
            [Length] = RightsDecisionSearchClient.PageSize.ToString(CultureInfo.InvariantCulture)
        };
        if (kdk)
            AddKdkFields(fields, input, exact);
        else
            AddTihekFields(fields, input, exact);
        var request = new HttpRequestMessage(HttpMethod.Post, "https://" + host + path)
        {
            Content = new FormUrlEncodedContent(fields)
        };
        request.Headers.Referrer = new(index);
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return request;
    }

    internal static RightsDecisionDirectory Read(string source, byte[] bytes)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("data", out var collection) ||
                collection.ValueKind != JsonValueKind.Array || collection.GetArrayLength() > RightsDecisionSearchClient.PageSize ||
                !root.TryGetProperty("recordsFiltered", out var count) || !TryInt(count, out var total) || total < collection.GetArrayLength())
                throw RightsDecisionSearchClient.Changed();
            var items = collection.EnumerateArray()
                .Select(item => source == RightsDecisionSearchClient.Kdk ? ReadKdk(item) : ReadTihek(item))
                .Where(item => item is not null).Cast<RightsDecisionRow>().ToArray();
            if (collection.GetArrayLength() > 0 && items.Length == 0)
                throw RightsDecisionSearchClient.Changed();
            return new(items, total, items.Length != collection.GetArrayLength() || items.Any(row => row.Document is null));
        }
        catch (JsonException) { throw RightsDecisionSearchClient.Changed(); }
    }

    internal static bool IsTihekPdfPath(string path) => path.StartsWith(TihekPdfPath, StringComparison.Ordinal) &&
        BarePdf().IsMatch(path[TihekPdfPath.Length..]);

    internal static Uri? TihekPublishedPdf(string file) => BarePdf().IsMatch(file)
        ? new("https://" + OfficialBudgetHosts.Tihek + TihekPdfPath + file)
        : null;

    private static void AddKdkFields(Dictionary<string, string> fields, SearchRequest request, bool exact)
    {
        fields["basnoyil"] = exact ? request.Query[..4] : "";
        fields["basnosayi"] = exact ? request.Query[5..] : "";
        fields["karbas"] = FormatDate(request.Filters.From, "dd/MM/yyyy");
        fields["karbit"] = FormatDate(request.Filters.To, "dd/MM/yyyy");
        fields["evrakkonu"] = exact ? "" : request.Query;
        foreach (var name in new[] { "basbas", "basbit", "sikayetkonu", "konuidarekelimeleri", "kararTuru", "kararkelimeleri", "ortakalankelimeleri" })
            fields[name] = "";
        fields["order[0][column]"] = "0";
        fields["order[0][dir]"] = "desc";
        for (var i = 0; i < KdkColumns.Length; i++)
            AddColumn(fields, i, KdkColumns[i]);
        AddGlobalSearch(fields);
    }

    private static void AddTihekFields(Dictionary<string, string> fields, SearchRequest request, bool exact)
    {
        fields["kelime"] = request.Query;
        fields["yil1"] = exact ? request.Query[..4] : "";
        fields["yil2"] = fields["yil1"];
        fields["konu"] = "";
        AddColumn(fields, 0, "");
        AddColumn(fields, 1, "karar");
        AddGlobalSearch(fields);
    }

    private static void AddColumn(Dictionary<string, string> fields, int index, string name)
    {
        var prefix = $"columns[{index.ToString(CultureInfo.InvariantCulture)}]";
        fields[prefix + "[data]"] = name;
        fields[prefix + "[name]"] = "";
        fields[prefix + "[searchable]"] = "true";
        fields[prefix + "[orderable]"] = "true";
        fields[prefix + "[search][value]"] = "";
        fields[prefix + "[search][regex]"] = "false";
    }

    private static void AddGlobalSearch(Dictionary<string, string> fields)
    {
        fields["search[value]"] = "";
        fields["search[regex]"] = "false";
    }

    private static string FormatDate(string? value, string format) => SearchRequest.TryDate(value, out var day)
        ? day.ToString(format, CultureInfo.InvariantCulture) : "";

    private static RightsDecisionRow? ReadKdk(JsonElement row)
    {
        var number = Text(row, "sikayeT_NO");
        var decision = Text(row, "karaR_NO");
        var dateToken = Text(row, "karaR_TARIH");
        var type = Text(row, "karaR_TURU");
        var heading = Text(row, "evraK_KONU");
        if (!RightsDecisionSearchClient.Reference().IsMatch(number) || !NumericDecision().IsMatch(decision) ||
            !IsoDate().IsMatch(dateToken) || !SearchRequest.TryDate(dateToken[..10], out var date) ||
            type.Length is 0 or > 100 || heading.Length == 0)
            return null;
        var path = Text(row, "karaR_YAYIN_URL");
        Uri? address = null;
        if (KdkFile().IsMatch(path))
            address = new($"https://{OfficialBudgetHosts.Kdk}{KdkDownloadPath}?url={Uri.EscapeDataString(path)}&tarih={Uri.EscapeDataString(dateToken)}");
        return new(number, decision, "", date, type, heading, address);
    }

    private static RightsDecisionRow? ReadTihek(JsonElement row)
    {
        var heading = Text(row, "baslik");
        var number = HeadingNumber().Match(heading).Groups["number"].Value;
        var file = Text(row, "karar");
        var type = Text(row, "konu");
        if (!RightsDecisionSearchClient.Reference().IsMatch(number) || type.Length is 0 or > 100 ||
            TihekPublishedPdf(file) is not { } address || heading.Length > 200)
            return null;
        return new(number, number, "", null, type, heading, address);
    }

    private static string Text(JsonElement row, string key) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var value) &&
        value.ValueKind == JsonValueKind.String && value.GetString() is { } text ? text.Trim() : "";

    private static bool TryInt(JsonElement count, out int value)
    {
        value = 0;
        return count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out value) ||
            count.ValueKind == JsonValueKind.String && int.TryParse(count.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    [GeneratedRegex(@"\A[1-9][0-9]{0,9}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NumericDecision();

    [GeneratedRegex(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\.[0-9]{1,7})?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"\A[0-9]{8}\\[0-9]{1,12}\\Yayin\\Karar-[0-9]{4}-[0-9]{1,10}\.pdf\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex KdkFile();

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,80}\.pdf\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BarePdf();

    [GeneratedRegex(@"\A(?<number>[0-9]{4}/[1-9][0-9]{0,9})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex HeadingNumber();
}
