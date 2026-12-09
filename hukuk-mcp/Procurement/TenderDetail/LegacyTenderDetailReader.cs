using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class LegacyTenderDetailReader
{
    private const string RegistrationLabel = "İhale Kayıt No";
    private const string TitleLabel = "İhale Adı";
    private const string AuthorityLabel = "İhaleyi Yapan İdare Adı";
    private const string ProvinceLabel = "İdarenin İli";
    private const string MethodLabel = "İhale Türü - Usulü";
    private const string BranchLabel = "İhale Branş Kodları (OKAS)";
    private const string ApprovalLabel = "İhale Onay Tarihi";
    private const string StatusLabel = "İhale Durumu";
    private const string NoticeFormatLabel = "İlanın Şekli";
    private const string InitialNoticeDateLinks = "a[id^='ucBirBakistaIhale_dataListIlanTarihleri_'][id$='_lnkbuttonIlan']";

    internal static async Task<SearchDocument> Read(byte[] bytes, LegacyTenderLocator locator, DateTimeOffset observedAt,
        CancellationToken cancellation)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var document = await new HtmlParser().ParseDocumentAsync(stream, cancellation);
        var rows = document.QuerySelectorAll("tr").Select(row => row.Children.Where(cell => cell.LocalName is "th" or "td").ToArray())
            .Where(cells => cells.Length == 2).ToLookup(cells => Clean(cells[0].TextContent), cells => Clean(cells[1].TextContent), StringComparer.Ordinal);

        var registration = PublishedRegistration().Match(Field(rows, RegistrationLabel)).Groups[1].Value;
        var title = Field(rows, TitleLabel);
        var authority = Field(rows, AuthorityLabel);
        if (registration != locator.Registration || title.Length == 0 || authority.Length == 0)
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-legacy-tender-identity",
            ["linkScope"] = "published-tender-detail",
            ["idareAdi"] = authority
        };
        Add(details, "province", Field(rows, ProvinceLabel));
        Add(details, "tenderTypeAndMethod", Field(rows, MethodLabel));
        Add(details, "status", Field(rows, StatusLabel));
        Add(details, "okas", Field(rows, BranchLabel));
        Add(details, "noticeFormat", Field(rows, NoticeFormatLabel));
        var approval = Field(rows, ApprovalLabel);
        if (approval.Length > 0)
            details["tenderApprovalDate"] = IsoDate(approval);
        var initialNoticeDates = document.QuerySelectorAll(InitialNoticeDateLinks).Select(link => Clean(link.TextContent))
            .Where(label => label.Length > 0).Select(IsoDate).Distinct(StringComparer.Ordinal).ToArray();
        Add(details, "initialNoticeDates", string.Join(", ", initialNoticeDates));
        var nextAction = initialNoticeDates is [var initialNoticeDate]
            ? ProcurementHandoffs.Bulletin(registration, initialNoticeDate)
            : null;

        return new($"{ProcurementSources.TenderDetail}:{registration}", ProcurementSources.TenderDetail, title,
            locator.Address.AbsoluteUri, authority, registration, "", "", observedAt) { Details = details, NextAction = nextAction };
    }

    private static string Field(ILookup<string, string> rows, string label) => rows[label].Distinct(StringComparer.Ordinal).Take(2).ToArray() switch
    {
        [] => "",
        [var value] => value,
        _ => throw Changed()
    };

    private static string IsoDate(string input) => DateOnly.TryParseExact(input, "d.M.yyyy", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : throw Changed();

    private static void Add(Dictionary<string, string> details, string key, string value)
    {
        if (value.Length > 0)
            details[key] = value;
    }

    private static string Clean(string value) => Whitespace().Replace(value, " ").Trim().TrimEnd(':').TrimEnd();

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.ProcurementResponse));

    [GeneratedRegex(@"\A(20[0-9]{2}/[1-9][0-9]{0,8})(?:\s*e-ihale)?\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PublishedRegistration();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Whitespace();
}
