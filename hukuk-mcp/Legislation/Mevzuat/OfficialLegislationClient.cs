using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed class OfficialLegislationClient(OfficialTransport transport, TimeProvider clock)
{
    private const int PageSize = 5;
    private const string Origin = "https://www.mevzuat.gov.tr";
    private const string Endpoint = Origin + "/Anasayfa/MevzuatDatatable";

    internal async Task<SearchPage> Find(SearchRequest request, Action authorize, CancellationToken token)
    {
        var category = LegislationCategory.Find(request.LegislationType)!;
        var content = request.SearchIn == "content";
        using var message = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        message.Headers.Referrer = new Uri(Origin + "/");
        message.Headers.Add("Origin", Origin);
        message.Headers.Add("X-Requested-With", "XMLHttpRequest");
        message.Content = JsonContent.Create(new
        {
            draw = request.Page,
            columns = Enumerable.Range(0, 3).Select(_ => new
            {
                data = (string?)null, name = "", searchable = true, orderable = false,
                search = new { value = "", regex = false }
            }),
            order = Array.Empty<object>(),
            start = (request.Page - 1) * PageSize,
            length = PageSize,
            search = new { value = "", regex = false },
            parameters = FormFields(request, category, content)
        });

        var bytes = await transport.Fetch(message, 2 * 1024 * 1024, "application/json", token, authorize);
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            var data = Property(root, "data", "Data");
            var total = Number(Property(root, "recordsFiltered", "RecordsFiltered"));
            if (data.GetArrayLength() > PageSize || total < data.GetArrayLength())
            {
                throw Changed();
            }

            var now = clock.GetUtcNow();
            var candidates = new List<SearchDocument>();
            foreach (var row in data.EnumerateArray())
            {
                var number = Number(Property(row, "mevzuatNo", "MevzuatNo"));
                var series = Number(Property(row, "mevzuatTertip", "MevzuatTertip"));
                var type = Number(Property(row, "mevzuatTur", "MevzuatTur"));
                if (number < 1 || (type == 1 && number > 999999) ||
                    series is < 1 or > 9 || !category.ResponseTypes.Contains(type))
                {
                    throw Changed();
                }

                var name = ReadTitle(Property(row, "mevAdi", "MevAdi").GetString());
                var numberText = number.ToString(CultureInfo.InvariantCulture);
                var currentLaw = type == 1;
                var id = currentLaw ? "kanun:" + numberText : $"mevzuat:{type}:{series}:{numberText}";
                var address = currentLaw ? PdfAddress(numberText, series)
                    : $"{Origin}/mevzuat?MevzuatNo={numberText}&MevzuatTur={type}&MevzuatTertip={series}";
                candidates.Add(new SearchDocument(id, "kanun", name, address, "", numberText, "", "", now)
                {
                    LegislationType = LegislationCategory.DocumentType(type)
                });
            }

            var scope = request.LegislationType == "kanun" ? "official-law-" : "official-legislation-";
            return new SearchPage(candidates, total, PageSize, SearchScope: scope + request.SearchIn);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Changed();
        }
    }

    internal static string PdfAddress(string number, int series) => $"{Origin}/MevzuatMetin/1.{series}.{number}.pdf";

    // Exact MevzuatNo catalogue lookups, verified against the Düstur line on 2026-12-12.
    // Reuse a catalogue result from this session first. Never follow a redirect to discover a series.
    internal static string DefaultPdfAddress(string number) =>
        PdfAddress(number, number is "193" or "213" ? 4 : 5);

    private static Dictionary<string, string> FormFields(SearchRequest request, LegislationCategory category, bool content)
    {
        var fields = new Dictionary<string, string>
        {
            ["MevzuatTur"] = category.FormType,
            ["YonetmelikMevzuatTur"] = category.FormSubtype,
            ["AranacakIfade"] = request.Query,
            ["AranacakYer"] = content ? "3" : "2",
            ["BaslangicTarihi"] = "",
            ["BitisTarihi"] = ""
        };

        switch (category.FormType)
        {
            case "Kanun":
            case LegislationCategory.DecreeForm:
            case LegislationCategory.DecreeLawForm:
            case LegislationCategory.RepealedForm:
                fields["MevzuatNo"] = "";
                break;
            case "TumYonetmelik":
                fields["UniversiteId"] = "0";
                goto case "Teblig";
            case "Teblig":
                fields["KurumId"] = "0";
                fields["AltKurumId"] = "0";
                break;
            case "Tuzuk":
                fields["TuzukMevzuatTur"] = "2";
                break;
        }

        return fields;
    }

    private static string ReadTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 4000)
        {
            throw Changed();
        }

        using var document = new HtmlParser().ParseDocument(title);
        foreach (var node in document.QuerySelectorAll("script,style"))
        {
            node.Remove();
        }
        var text = string.Join(' ', (document.Body?.TextContent ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text is { Length: > 0 and <= 500 } ? text : throw Changed();
    }

    private static JsonElement Property(JsonElement parent, string key, string alternate) =>
        parent.TryGetProperty(key, out var value) ? value : parent.GetProperty(alternate);

    private static int Number(JsonElement value) => value.ValueKind == JsonValueKind.String
        ? int.Parse(value.GetString()!, NumberStyles.None, CultureInfo.InvariantCulture)
        : value.GetInt32();

    private static ResearchFailure Changed() => new("source-changed", "Mevzuat araması beklenen künye veya belge türünü döndürmedi.");
}
