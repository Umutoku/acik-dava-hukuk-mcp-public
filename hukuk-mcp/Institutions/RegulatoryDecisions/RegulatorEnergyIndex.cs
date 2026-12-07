using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class RegulatorEnergyIndex
{
    private const string Origin = "https://" + OfficialBudgetHosts.EnergyAuthority;
    internal const string Series = Origin + "/detay/icerik/3-1517/elektrik-piyasasi-duzenleyici-tarife-kurul-kararlari";
    internal const string Listing = Origin + "/Detay/GetFastAccessList";
    private const string Document = Origin + "/Detay/DownloadDocument?id=";
    internal const int TariffSeriesId = 14799;

    internal static (IReadOnlyList<RegulatorDecisionRow> Rows, bool Incomplete) Read(byte[] bytes)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            if (root.GetProperty("State").GetInt32() != 1 || root.GetProperty("Type").GetInt32() != 1 ||
                root.GetProperty("fId").GetInt32() != TariffSeriesId)
                throw RegulatorDecisionSearchClient.Changed();
            var decisions = new List<RegulatorDecisionRow>();
            var incomplete = false;
            foreach (var item in root.GetProperty("model").EnumerateArray())
            {
                var number = Field(item, "Number");
                var title = RegulatorPublicationMarkup.Compact(WebUtility.HtmlDecode(Field(item, "Title")));
                if (!RegulatorDecisionSelector.EnergyNumber().IsMatch(number) || title.Length is < 2 or > 700 ||
                    !RegulatorPublicationMarkup.TryDay(Field(item, "Date"), out var date))
                {
                    incomplete = true;
                    continue;
                }

                var issue = Field(item, "RgNumber");
                var publication = RegulatorPublicationMarkup.TryDay(Field(item, "RgDate"), out var day) ? day : (DateOnly?)null;
                var (address, media) = Attachment(item);
                decisions.Add(new(number, date, title, address, publication,
                    GazetteIssue: GazetteNumber().IsMatch(issue) ? issue : null, MediaType: media));
            }
            return decisions.Count > 0 ? (decisions, incomplete) : throw RegulatorDecisionSearchClient.Changed();
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw RegulatorDecisionSearchClient.Changed();
        }
    }

    private static (Uri Address, string? Media) Attachment(JsonElement item)
    {
        if (!item.TryGetProperty("FastAccessDetail", out var details) || details.ValueKind != JsonValueKind.Array)
            return (new(Series), null);

        var documents = details.EnumerateArray().Where(detail => detail.GetProperty("IsFileType").GetInt32() == 1)
            .Select(detail => (Id: Field(detail, "ContentId"), Type: detail.GetProperty("ContentType").GetInt32()))
            .Where(document => ContentId().IsMatch(document.Id)).Distinct().Take(2).ToArray();
        if (documents.Length != 1)
            return (new(Series), null);

        var selected = documents[0];
        return (new(Document + Uri.EscapeDataString(selected.Id)), selected.Type switch
        {
            8 => RegulatorDecisionDocument.PdfMediaType,
            11 => RegulatorDecisionDocument.WordMediaType,
            _ => null
        });
    }

    private static string Field(JsonElement row, string name) =>
        row.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()?.Trim() ?? "" : "";

    [GeneratedRegex(@"\A[A-Za-z0-9+/]{8,40}={0,2}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ContentId();

    [GeneratedRegex(@"\A[1-9][0-9]{3,5}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex GazetteNumber();
}
