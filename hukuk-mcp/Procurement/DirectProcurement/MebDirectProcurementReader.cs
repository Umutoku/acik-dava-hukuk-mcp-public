using System.Globalization;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static class MebDirectProcurementReader
{
    private const string NoticeTable = "section.article .article-detay table";
    private const string PublicationSelector = "section.article .info-item span";
    private const string PublicationPrefix = "Yayın :";
    private const string NumberLabel = "Doğrudan Temin Numarası";
    private const string TitleLabel = "İşin Adı";
    private const string ScopeLabel = "Doğrudan Temin Kapsamı";
    private const string BasisLabel = "Doğrudan Temin Maddesi";
    private const string TypeLabel = "Doğrudan Temin Türü";
    private const string DeadlineLabel = "Fiyat Teklifinin Verileceği Son Tarih";
    private const string DecisionLabel = "Kesinleşen İhale Kararı Tarih /Saat";
    private const string NoticeHeading = "DOĞRUDAN TEMİN DUYURUSU";
    private const string ResultHeading = "DOĞRUDAN TEMİN SONUÇ DUYURUSU";
    private static readonly string[] Dates = ["d.M.yyyy", "d/M/yyyy"];
    private static readonly string[] Timestamps = ["d.M.yyyy H:mm", "d/M/yyyy H:mm"];

    internal static SearchDocument Read(byte[] bytes, MebDirectProcurementNotice notice, DateTimeOffset observedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var tables = html.QuerySelectorAll(NoticeTable).Select(table => (Table: table, Fields: Rows(table)))
            .Where(row => row.Fields.Contains(NumberLabel)).Take(2).ToArray();
        if (tables is not [var exact] || NoticeKind(exact.Table.PreviousElementSibling) != notice.Kind)
            throw Changed();

        var fields = exact.Fields;
        var number = Field(fields, NumberLabel);
        var title = Field(fields, TitleLabel);
        var type = Field(fields, TypeLabel);
        var publication = html.QuerySelectorAll(PublicationSelector).Select(Text)
            .Where(text => text.StartsWith(PublicationPrefix, StringComparison.Ordinal)).Take(2).ToArray();
        if (number != notice.Registration || title.Length is < 1 or > 450 || type.Length is < 1 or > 100 ||
            publication is not [var published] || !TryTimestamp(published[PublicationPrefix.Length..].Trim(), out var publicationTime))
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-meb-direct-procurement-identity",
            ["documentKind"] = "direct-procurement-notice",
            ["noticeType"] = notice.Kind,
            ["publicationDate"] = IsoDate(publicationTime),
            ["procurementType"] = type
        };
        Add(details, "procurementScope", Field(fields, ScopeLabel));
        Add(details, "procurementBasis", Field(fields, BasisLabel));
        var decisionDate = ReadNoticeDate(fields, notice.Kind, details);
        return new($"{ProcurementSources.MebNotice}:{notice.Registration}", ProcurementSources.MebNotice, title,
            notice.Address.AbsoluteUri, MebDirectProcurementClient.Publisher, "", notice.Registration, decisionDate, observedAt)
        { Details = details };
    }

    private static string ReadNoticeDate(ILookup<string, string> fields, string kind, Dictionary<string, string> details)
    {
        if (kind == MebDirectProcurementClient.Announcement)
        {
            if (!TryTimestamp(Field(fields, DeadlineLabel), out var deadline))
                throw Changed();
            details["submissionDeadlineLocal"] = deadline.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
            return "";
        }

        var value = Field(fields, DecisionLabel);
        if (!DateOnly.TryParseExact(value, Dates, CultureInfo.InvariantCulture, DateTimeStyles.None, out var decision))
            throw Changed();
        return decision.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static ILookup<string, string> Rows(IElement table) => table.QuerySelectorAll("tr").Select(row => row.Children)
        .Where(cells => cells.Length == 2).ToLookup(cells => Text(cells[0]), cells => Text(cells[1]), StringComparer.Ordinal);

    private static string Field(ILookup<string, string> fields, string label) => fields[label].Take(2).ToArray() switch
    {
        [] => "",
        [var value] => value,
        _ => throw Changed()
    };

    private static string? NoticeKind(IElement? heading) => heading is null ? null : Text(heading) switch
    {
        NoticeHeading => MebDirectProcurementClient.Announcement,
        ResultHeading => MebDirectProcurementClient.ResultAnnouncement,
        _ => null
    };

    private static void Add(Dictionary<string, string> details, string key, string value)
    {
        if (value.Length is > 0 and <= 150)
            details[key] = value;
    }

    private static bool TryTimestamp(string value, out DateTime time) =>
        DateTime.TryParseExact(value, Timestamps, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static string IsoDate(DateTime time) => time.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Text(IElement element) => RegulatorPublicationMarkup.Compact(element.TextContent);
    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.ProcurementResponse));
}
