using System.Globalization;
using System.Security.Cryptography;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static class EGovernmentTenderReader
{
    private const string DetailStage = "İhale Detayı";
    private const string TenderRegistration = "İhale Kayıt No";
    private const string TenderTitle = "İhale Adı";
    private const string TenderAuthority = "İhaleyi Yapan İdare";
    private const string TenderDate = "İhale Tarih Saati";
    private const string TenderType = "İhale Türü";
    private const string TenderProcedure = "İhale Usulü";
    private const string TenderStatus = "İhale Durumu";
    private const string NoticeTable = "İlan Bilgileri";
    private const int MaximumEntries = 40;
    private static readonly string[] NoticeColumns =
        ["Bülten Sayfa No", "Bülten Sayı", "İlan Başlığı", "İlan Bilgisi", "İlan Tarihi", "İlan Tipi"];

    internal static bool RequiresVerification(byte[] html) => RightsDecisionDocument.RequiresVerification(html);

    internal static IReadOnlyList<SearchDocument> Read(byte[] html, string source, string registration, string address,
        DateTimeOffset observedAt, CancellationToken cancellation)
    {
        using var stream = new MemoryStream(html, writable: false);
        using var document = new HtmlParser().ParseDocument(stream);
        cancellation.ThrowIfCancellationRequested();
        var content = document.QuerySelector("section.serviceContainer");
        if (Content(document.QuerySelector("ol.progressMeter li.current")) != DetailStage || content is null)
            throw Changed();
        var details = ReadDetails(content);
        if (Field(details, TenderRegistration) != registration ||
            Field(details, TenderTitle) is not { Length: > 0 } title ||
            Field(details, TenderAuthority) is not { Length: > 0 } authority)
            throw Changed();

        var digest = Convert.ToHexStringLower(SHA256.HashData(html));
        var context = new Dictionary<string, string>
        {
            ["publisherRoute"] = "e-devlet",
            ["linkScope"] = "official-tender-detail",
            ["tenderTitle"] = title,
            ["idareAdi"] = authority,
            ["tenderDate"] = IsoDate(Field(details, TenderDate)),
            ["tenderType"] = Field(details, TenderType),
            ["tenderProcedure"] = Field(details, TenderProcedure),
            ["tenderStatus"] = Field(details, TenderStatus),
        };

        var tables = content.QuerySelectorAll("table").Where(table => table.GetAttribute("summary") == NoticeTable).ToArray();
        if (tables is [])
        {
            if (content.QuerySelector("table.resultTable") is not null)
                throw Changed();
            return [Record("detail", title, "", context)];
        }
        if (tables is not [var notices] || !notices.QuerySelectorAll("thead th").Select(Content).SequenceEqual(NoticeColumns))
            throw Changed();

        var rows = notices.QuerySelectorAll("tbody tr");
        if (rows.Length is 0 or > MaximumEntries)
            throw Changed();
        var results = new List<SearchDocument>(rows.Length);
        var identities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            cancellation.ThrowIfCancellationRequested();
            var cells = row.Children.Where(child => child.LocalName == "td").Select(Content).ToArray();
            if (cells is not [var page, var issue, var headline, _, var published, var type] ||
                headline.Length == 0 || type.Length == 0 || !IsNumber(page) || !IsNumber(issue) ||
                IsoDate(published) is not { Length: > 0 } date)
                throw Changed();
            var identity = $"{date}:{issue}:{page}:{type}";
            if (!identities.Add(identity))
                throw Changed();
            results.Add(Record(identity, headline, date, new(context) { ["noticeDate"] = date, ["noticeType"] = type,
                ["bulletinIssue"] = issue, ["bulletinPage"] = page }));
        }
        return results;

        SearchDocument Record(string id, string name, string date, Dictionary<string, string> metadata) =>
            new($"{source}:edevlet:{registration}:{id}", source, name, address, authority, registration, "", date,
                observedAt, digest) { Details = metadata, NextAction = ProcurementHandoffs.Bulletin(registration, date) };
    }

    private static Dictionary<string, string> ReadDetails(IElement scope)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var label in scope.QuerySelectorAll("dl.compact dt"))
            if (label.NextElementSibling is not { LocalName: "dd" } value || !fields.TryAdd(Content(label), Content(value)))
                throw Changed();
        return fields;
    }

    private static string Field(Dictionary<string, string> values, string key) => values.GetValueOrDefault(key) ?? "";

    private static string IsoDate(string value) => value.Length >= 10 &&
        DateOnly.TryParseExact(value[..10], "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ?
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

    private static bool IsNumber(string value) => value.Length is > 0 and <= 6 && value.All(char.IsAsciiDigit);

    private static string Content(IElement? element) => RegulatorPublicationMarkup.Compact(element?.TextContent ?? "");

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.ProcurementResponse));
}
