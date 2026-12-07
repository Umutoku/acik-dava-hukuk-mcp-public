using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.CourtPortalSearchClient;

namespace AcikDava.HukukMcp;

internal sealed class SayistaySearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal const string Origin = "https://www.sayistay.gov.tr";
    private const int PageSize = 5;

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        var (path, field, dateField, numberField, courtField, order, columns) = input.Source switch
        {
            "sayistay-daire" => ("KararlarDaire", "WEBKARARMETNI", "KARARTRH", "KARARNO", "YARGILAMADAIRESI", 1,
                new[] { "YARGILAMADAIRESI", "KARARTRH", "KARARNO", "YARGILAMADAIRESI", "WEBKARARMETNI", "" }),
            "sayistay-temyiz" => ("KararlarTemyiz", "TEMYIZKARAR", "TEMYIZTUTANAKTARIHI", "TEMYIZTUTANAKNO", "ILAMDAIRESI", 1,
                new[] { "TEMYIZTUTANAKTARIHI", "TEMYIZTUTANAKTARIHI", "ILAMDAIRESI", "TEMYIZKARAR", "" }),
            "sayistay-genel" => ("KararlarGenelKurul", "KARARTAMAMI", "KARARTARIH", "KARARNO", "", 2,
                new[] { "KARARNO", "KARARNO", "KARARTARIH", "KARAROZETI", "" }),
            _ => throw Changed()
        };

        var fields = new Dictionary<string, string>
        {
            ["draw"] = "1", ["start"] = ((input.Page - 1) * PageSize).ToString(CultureInfo.InvariantCulture),
            ["length"] = PageSize.ToString(CultureInfo.InvariantCulture), [path + "Ara." + field] = input.Query,
            ["order[0][column]"] = order.ToString(CultureInfo.InvariantCulture), ["order[0][dir]"] = "desc",
            ["search[value]"] = "", ["search[regex]"] = "false"
        };
        for (var index = 0; index < columns.Length; index++)
        {
            var key = $"columns[{index}]";
            fields[key + "[data]"] = columns[index];
            fields[key + "[name]"] = "";
            fields[key + "[searchable]"] = "true";
            fields[key + "[orderable]"] = "true";
            fields[key + "[search][value]"] = "";
            fields[key + "[search][regex]"] = "false";
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, Origin + "/" + path + "/DataTablesList")
        {
            Content = new FormUrlEncodedContent(fields)
        };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var bytes = await transport.Fetch(request, 2 * 1024 * 1024, "application/json", token, authorize);
        return ReadPage(bytes, input.Source, path, (Date: dateField, Number: numberField, Court: courtField));
    }

    private SearchPage ReadPage(byte[] bytes, string source, string path, (string Date, string Number, string Court) columns)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            var rows = root.GetProperty("data");
            var total = root.GetProperty("recordsFiltered").GetInt32();
            if (rows.GetArrayLength() > PageSize || total < rows.GetArrayLength())
                throw Changed();

            var results = new List<SearchDocument>();
            var now = clock.GetUtcNow();
            foreach (var row in rows.EnumerateArray())
            {
                var id = Field(row, "Id");
                if (!Regex.IsMatch(id, @"\A[1-9][0-9]{0,18}\z") && !Guid.TryParseExact(id, "D", out _))
                    throw Changed();
                var number = Field(row, columns.Number);
                var date = Field(row, columns.Date);
                if (date.Length >= 10 && DateOnly.TryParseExact(date[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _))
                    date = date[..10];
                var court = columns.Court.Length == 0 ? "Sayıştay Genel Kurulu" : Field(row, columns.Court);
                var label = source == "sayistay-temyiz" ? "Sayıştay Temyiz Kurulu" :
                    source == "sayistay-genel" ? "Sayıştay Genel Kurulu" : "Sayıştay Daire Kararı";
                results.Add(new SearchDocument(source + ":" + id, source,
                    number.Length > 0 ? label + " · " + number : label,
                    Origin + "/" + path + "/Detay/" + id, court, Field(row, "DOSYANO"), number, date, now));
            }
            return new SearchPage(results, total, PageSize, SearchScope: source);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Changed();
        }
    }
}
