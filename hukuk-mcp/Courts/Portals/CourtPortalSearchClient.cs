using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed class CourtPortalSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new CourtPortalSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SelectCacheFilters);

    internal const string AymOrigin = "https://kararlarbilgibankasi.anayasa.gov.tr";
    internal const string AymEndpoint = AymOrigin + "/api/core/public/search";
    internal const string DisputeEndpoint = "https://kararlar.uyusmazlik.gov.tr/";
    private const int PageSize = 5;

    internal static bool Supports(string? source) => source is
        "aym-norm" or "aym-individual" or "uyusmazlik" or "sayistay-daire" or "sayistay-temyiz" or "sayistay-genel";

    private static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (source == "uyusmazlik" && page != 1)
            throw new ResearchFailure("unsupported-filter", "Uyuşmazlık Mahkemesi kamu formunda ilk sonuç sayfası desteklenir.");
        if (source == CourtDecisionSources.AymIndividual && !string.IsNullOrEmpty(filters.EsasNo))
            throw new ResearchFailure("unsupported-filter", "AYM bireysel başvuru numarasını sorgu alanına girin.");
        if (source == CourtDecisionSources.AymNorm && IsCitation(query) &&
            !string.IsNullOrEmpty(filters.EsasNo) && filters.EsasNo != query)
            throw new ResearchFailure("invalid-query", "Sorgudaki esas numarası ile esas numarası filtresi farklı.");
        if (source is "sayistay-daire" or "sayistay-temyiz" or "sayistay-genel" &&
            (!string.IsNullOrEmpty(filters.EsasNo) || !string.IsNullOrEmpty(filters.KararNo)))
            throw new ResearchFailure("unsupported-filter", "Bu Sayıştay akışında karar metni, daire ve tarih filtreleri desteklenir.");
    }

    private static SearchCacheFilters SelectCacheFilters(SearchRequest request) =>
        request.Source == CourtDecisionSources.AymNorm ? new(request.Filters.EsasNo, request.Filters.KararNo) : default;

    internal Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token) => input.Source switch
    {
        "aym-norm" or "aym-individual" => Aym(input, authorize, token),
        "uyusmazlik" => Dispute(input, authorize, token),
        _ => new SayistaySearchClient(transport, clock).Search(input, authorize, token)
    };

    private async Task<SearchPage> Aym(SearchRequest input, Action authorize, CancellationToken token)
    {
        var norm = input.Source == CourtDecisionSources.AymNorm;
        var kind = norm ? CourtDecisionSources.NormKind : CourtDecisionSources.IndividualKind;
        var knownCitation = IsCitation(input.Query);
        var criteria = new Dictionary<string, object>
        {
            ["kararTipi"] = kind,
            ["page"] = input.Page - 1,
            ["size"] = PageSize,
            ["sort"] = "yayinTarihi",
            ["order"] = "desc",
            [knownCitation ? norm ? "esasNo" : "basvuruNo" : "query"] = input.Query
        };
        if (norm && !string.IsNullOrEmpty(input.Filters.EsasNo))
        {
            criteria["esasNo"] = input.Filters.EsasNo;
        }
        if (norm && !string.IsNullOrEmpty(input.Filters.KararNo))
        {
            criteria["kararNo"] = input.Filters.KararNo;
        }
        using var message = new HttpRequestMessage(HttpMethod.Post, AymEndpoint) { Content = JsonContent.Create(criteria) };
        var bytes = await transport.Fetch(message, 2 * 1024 * 1024, "application/json", token, authorize);
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            var rows = root.GetProperty("data");
            var total = root.GetProperty("total").GetInt32();
            if (rows.GetArrayLength() > PageSize || total < rows.GetArrayLength())
                throw Changed();
            var results = new List<SearchDocument>();
            var now = clock.GetUtcNow();
            foreach (var row in rows.EnumerateArray())
            {
                if (Field(row, "kararTipi") != kind || !Guid.TryParseExact(Field(row, "id"), "D", out var id))
                    throw Changed();
                if (!IsPublicAymRow(row, norm))
                    continue;
                var number = Field(row, norm ? "esasNo" : "basvuruNo");
                var decision = norm ? Field(row, "kararNo") : "";
                if (!IsCitation(number) || norm && !IsCitation(decision))
                    throw Changed();

                var title = norm ? $"AYM Norm Denetimi · E. {number} / K. {decision}" : $"AYM Bireysel Başvuru · {number}";
                results.Add(new SearchDocument(input.Source + ":" + id.ToString("D"), input.Source, title,
                    AymDecisionReader.Link(kind, id),
                    norm ? CourtDecisionSources.ConstitutionalCourt : Field(row, "kararVerenBirimLabel"),
                    norm ? number : "", norm ? decision : number, Field(row, "kararTarihi"), now));
            }
            return new SearchPage(results, total, PageSize, SearchScope: input.Source);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Changed();
        }
    }

    private async Task<SearchPage> Dispute(SearchRequest input, Action authorize, CancellationToken token)
    {
        // Submit the anonymous Web Forms search exactly as the public page provides it.
        using var get = new HttpRequestMessage(HttpMethod.Get, DisputeEndpoint);
        var landing = await transport.Fetch(get, 1024 * 1024, "text/html", token, authorize);
        using var form = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(landing));
        if (form.QuerySelector("form#form1 #btnSearch") is null ||
            form.QuerySelector("form#form1 input[name=__VIEWSTATE]") is null ||
            form.QuerySelector("form#form1 input[name=__EVENTVALIDATION]") is null)
            throw Changed();
        var fields = form.QuerySelectorAll("form#form1 input[type=hidden]")
            .Where(item => item.GetAttribute("name") is "__VIEWSTATE" or "__VIEWSTATEGENERATOR" or "__EVENTVALIDATION" or "__EVENTTARGET" or "__EVENTARGUMENT")
            .Select(item => new KeyValuePair<string, string>(item.GetAttribute("name")!, item.GetAttribute("value") ?? ""))
            .ToList();
        fields.Add(new("txtSearch", input.Query));
        fields.Add(new("rblSearchScope", "All"));
        fields.Add(new("btnSearch", "Ara"));

        using var post = new HttpRequestMessage(HttpMethod.Post, DisputeEndpoint)
        {
            Content = new FormUrlEncodedContent(fields)
        };
        var bytes = await transport.FetchFollowing(get.RequestUri!, post, 1024 * 1024, "text/html", token);
        using var result = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        if (result.QuerySelector("#txtSearch")?.GetAttribute("value") != input.Query)
            throw Changed();

        var documents = new List<SearchDocument>();
        var now = clock.GetUtcNow();
        foreach (var row in result.QuerySelectorAll("#GridView1 tr"))
        {
            var cells = row.QuerySelectorAll("td");
            if (cells.Length != 4)
                continue;
            var docket = cells[0].TextContent.Trim();
            var decision = cells[1].TextContent.Trim();
            var date = cells[2].TextContent.Trim();
            var target = cells[3].QuerySelector("a")?.GetAttribute("href") ?? "";
            if (!IsCitation(docket) || !IsCitation(decision) || !Regex.IsMatch(target, @"\A/?Uploads/[0-9]{4}-[0-9]{1,12}\.pdf\z") ||
                !DateOnly.TryParseExact(date, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                throw Changed();
            documents.Add(new SearchDocument("uyusmazlik:" + docket + ":" + decision, input.Source,
                $"Uyuşmazlık Mahkemesi · E. {docket} / K. {decision}", DisputeEndpoint + target.TrimStart('/'),
                "Uyuşmazlık Mahkemesi", docket, decision, parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), now));
        }

        return new SearchPage(documents, documents.Count, 20, SearchScope: "uyusmazlik-first-page",
            TotalKnown: false, HasMore: documents.Count == 20);
    }

    internal static bool IsCitation(string value) => Regex.IsMatch(value, @"\A[0-9]{4}/[0-9]{1,12}\z");

    internal static bool IsPublicAymRow(JsonElement row, bool norm)
    {
        if (!row.TryGetProperty("gizlilik", out var privacy))
            return norm;
        return privacy.ValueKind == JsonValueKind.False || norm && privacy.ValueKind == JsonValueKind.Null;
    }

    internal static string Field(JsonElement row, string key)
    {
        if (!row.TryGetProperty(key, out var field) || field.ValueKind is not (JsonValueKind.Number or JsonValueKind.String))
            return "";
        var value = field.ToString().Trim();
        return value.Length <= 200 && !value.Any(char.IsControl) ? value : "";
    }

    internal static ResearchFailure Changed() => new("source-changed", "Resmî karar araması beklenen sonuç biçimini döndürmedi.");
}
