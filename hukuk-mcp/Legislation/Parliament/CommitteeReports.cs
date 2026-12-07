using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class CommitteeReports
{
    private const int FirstPeriod = 21;
    private const int LastPeriod = 28;
    private const string PeriodField = "OrtakDonemId";
    private const string NumberField = "SiraSayisiNumarasi";
    private const string QueryField = "Kelime";
    private const string NumberColumn = "siraSayisi";
    private const string DateColumn = "dagitimTarihi";
    private const string TitleColumn = "baslik";
    private const string PdfLinkSelector = "a[href]";
    private const string TitleSelector = ".onerge-ozeti";
    private const string TitleEndSelector = ".line, .row";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    // Values are the published option IDs on the TBMM search form, in period order.
    private static readonly string[] PeriodIds =
    [
        "f72877c2-f50d-037b-e050-007f01005610", "f72877c2-f50c-037b-e050-007f01005610",
        "f72877c2-f50b-037b-e050-007f01005610", "f72877c2-f50a-037b-e050-007f01005610",
        "f72877c2-f509-037b-e050-007f01005610", "f72877c2-f51d-037b-e050-007f01005610",
        "f72877c2-f508-037b-e050-007f01005610", "134155f0-c3d6-4d24-893b-f3a2ef695ae7"
    ];
    internal static readonly string[] Columns = [NumberColumn, DateColumn, TitleColumn];

    internal static void Validate(string query, int? period)
    {
        if (period is < FirstPeriod or > LastPeriod ||
            (query.All(char.IsAsciiDigit) && !ValidNumber(query)))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.InvalidCommittee));
    }

    internal static void AddFields(Dictionary<string, string> fields, string query, int? period)
    {
        fields[PeriodField] = PeriodIds[(period ?? LastPeriod) - FirstPeriod];
        fields[ValidNumber(query) ? NumberField : QueryField] = query;
    }

    internal static SearchDocument Read(JsonElement row, int? period, DateTimeOffset now)
    {
        var parser = new HtmlParser();
        using var numberCell = parser.ParseDocument(row.GetProperty(NumberColumn).GetString() ?? "");
        var link = numberCell.QuerySelector(PdfLinkSelector);
        var number = link?.TextContent.Trim();
        var address = link?.GetAttribute("href");
        using var titleCell = parser.ParseDocument(row.GetProperty(TitleColumn).GetString() ?? "");
        foreach (var node in titleCell.QuerySelectorAll(TitleEndSelector))
            node.Remove();
        var title = titleCell.QuerySelector(TitleSelector)?.TextContent.Trim();
        if (number is null || !ValidNumber(number) || address is null || !OfficialReport().IsMatch(address) ||
            string.IsNullOrWhiteSpace(title) || !DateOnly.TryParseExact(row.GetProperty(DateColumn).GetString(), "d/M/yyyy",
                Turkish, DateTimeStyles.None, out var date))
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.InvalidCommitteeResponse));
        var legislature = (period ?? LastPeriod).ToString(CultureInfo.InvariantCulture);
        var publicationDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new SearchDocument($"{LegislativeSources.Committee}:{legislature}:{number}", LegislativeSources.Committee,
            title, address, "", number, "", publicationDate, now)
        {
            Details = new Dictionary<string, string> { ["period"] = legislature, ["reportNumber"] = number, ["distributionDate"] = publicationDate }
        };
    }

    private static bool ValidNumber(string value) =>
        value.Length <= 8 && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0;

    [GeneratedRegex(@"\Ahttps://cdn\.tbmm\.gov\.tr/KKBSPublicFile/D[0-9]{1,2}/Y[0-9]{1,2}/T[0-9]{1,2}/DosyaKomisyonRaporunuVerdi/[a-fA-F0-9-]{36}\.pdf\z")]
    private static partial Regex OfficialReport();
}
