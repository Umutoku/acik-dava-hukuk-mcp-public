using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.DirectDecisionPayload;

namespace AcikDava.HukukMcp;

internal sealed class DirectDecisionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new DirectDecisionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SelectCacheFilters);

    private const int MaxJsonBytes = 1024 * 1024;
    private const string KybPortal = "https://kyb.uyap.gov.tr";
    private static readonly JsonSerializerOptions OmitNulls = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly Regex KybTable = new(
        """<table\b[^>]*\bid\s*=\s*["']detayAramaSonuclar["']""", RegexOptions.IgnoreCase,
        TimeSpan.FromMilliseconds(100));
    private static readonly Regex KybChallenge = new(
        """(?:\bid\s*=\s*["']isDisplayCaptcha["'][^>]*>\s*true\s*<|\bclass\s*=\s*["'][^"']*\bg-recaptcha\b)""",
        RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));

    internal static bool Supports(string source) =>
        source is CourtDecisionSources.CourtOfCassation or CourtDecisionSources.CouncilOfState or CourtDecisionSources.UyapPrecedent or "kyb";

    private static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (source is CourtDecisionSources.CouncilOfState or CourtDecisionSources.UyapPrecedent && page != 1)
            throw new ResearchFailure("unsupported-filter", "Bu portal aramasında yalnız ilk sonuç sayfası desteklenir.");
        if (!string.IsNullOrEmpty(filters.EffectiveOn))
            throw new ResearchFailure("unsupported-filter", "Yürürlük tarihi filtresi mevzuat aramasına aittir.");
        if (source == "kyb" && query.Length < 3)
            throw new ResearchFailure("invalid-query", "KYB portalı en az üç karakterli bir arama ifadesi ister.");
    }

    private static SearchCacheFilters SelectCacheFilters(SearchRequest request) =>
        request.Source == "kyb" ? default : SearchCacheFilters.All(request);

    internal Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token) => input.Source switch
    {
        CourtDecisionSources.CourtOfCassation => Yargitay(input, authorize, token),
        "kyb" => Kyb(input, authorize, token),
        _ => Emsal(input, authorize, token)
    };

    private async Task<SearchPage> Yargitay(SearchRequest input, Action authorize, CancellationToken token)
    {
        var page = input.Page - 1;
        var address = new StringBuilder(FormattableString.Invariant(
            $"{CourtDecisionSources.YargitayApi}?page={page}&size={PageSize}&searchText={Uri.EscapeDataString(input.Query)}"));
        AppendYargitayCitation(address, "esas", input.Filters.EsasNo);
        AppendYargitayCitation(address, "karar", input.Filters.KararNo);
        if (!string.IsNullOrEmpty(input.Filters.From))
            address.Append("&kararTarihiMin=").Append(Uri.EscapeDataString(input.Filters.From));
        if (!string.IsNullOrEmpty(input.Filters.To))
            address.Append("&kararTarihiMax=").Append(Uri.EscapeDataString(input.Filters.To));
        using var request = new HttpRequestMessage(HttpMethod.Get, address.ToString());
        var bytes = await transport.Fetch(request, MaxJsonBytes, "application/json", token, authorize);
        return Parse(bytes, input, root =>
        {
            if (root.GetProperty("number").GetInt32() != page || root.GetProperty("size").GetInt32() != PageSize)
            {
                throw Changed();
            }
            return (root.GetProperty("content"), root.GetProperty("totalElements").GetInt32());
        }, row =>
        {
            if (!Guid.TryParseExact(Field(row, "id"), "D", out var id))
            {
                throw Changed();
            }
            return Result(input.Source, id.ToString("D"), $"{CourtDecisionSources.YargitayPortal}{id:D}",
                Field(row, "daireAdi"), Number(row, "dosyaYil", "dosyaSira"),
                Number(row, "kararYil", "kararSira"), Field(row, "kararTarihi"));
        });
    }

    private static void AppendYargitayCitation(StringBuilder query, string prefix, string? citation)
    {
        if (string.IsNullOrEmpty(citation))
            return;
        var separator = citation.IndexOf('/');
        var year = citation[..separator];
        var order = citation[(separator + 1)..];
        query.Append('&').Append(prefix).Append("YilMin=").Append(year)
            .Append('&').Append(prefix).Append("YilMax=").Append(year)
            .Append('&').Append(prefix).Append("SiraMin=").Append(order)
            .Append('&').Append(prefix).Append("SiraMax=").Append(order);
    }

    private async Task<SearchPage> Emsal(SearchRequest input, Action authorize, CancellationToken token)
    {
        var danistay = input.Source == CourtDecisionSources.CouncilOfState;
        var portal = danistay ? "https://karararama.danistay.gov.tr" : "https://emsal.uyap.gov.tr";
        var (docketYear, docketOrder) = EmsalCitation(input.Filters.EsasNo);
        var (decisionYear, decisionOrder) = EmsalCitation(input.Filters.KararNo);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://bedesten.adalet.gov.tr/emsal-karar/getEmsalKarar")
        {
            Content = JsonContent.Create(new
            {
                data = new
                {
                    itemTypeList = danistay ? new[] { "DANISTAYKARAR" } : null,
                    andKelimeler = new[] { input.Query },
                    orKelimeler = Array.Empty<string>(),
                    notKelimeler = Array.Empty<string>(),
                    esasNoYil = docketYear,
                    esasNoSiraStart = docketOrder,
                    esasNoSiraEnd = docketOrder,
                    kararNoYil = decisionYear,
                    kararNoSiraStart = decisionOrder,
                    kararNoSiraEnd = decisionOrder,
                    kararTarihiStart = string.IsNullOrEmpty(input.Filters.From) ? null : input.Filters.From + "T00:00:00",
                    kararTarihiEnd = string.IsNullOrEmpty(input.Filters.To) ? null : input.Filters.To + "T23:59:59.999999999",
                    sortFieldKod = danistay ? (int?)null : 0,
                    sortDirection = danistay ? null : "DESC",
                    pageSize = PageSize
                }
            }, options: OmitNulls)
        };
        var bytes = await transport.Fetch(request, MaxJsonBytes, "application/json", token, authorize);
        // Both portals return an initial ranked set. The response total does not grant navigation.
        return Parse(bytes, input, root =>
        {
            if (Field(root.GetProperty("metadata"), "FMTY") != "SUCCESS")
            {
                throw Changed();
            }
            var data = root.GetProperty("data");
            return (data.GetProperty("emsalKararList"), data.GetProperty("total").GetInt32());
        }, row =>
        {
            if (danistay && row.TryGetProperty("itemType", out var kind) && kind.ValueKind != JsonValueKind.Null &&
                Field(kind, "name") != "DANISTAYKARAR")
                throw Changed();
            var id = NumericId(row, "documentId");
            return Result(input.Source, id, $"{portal}/karar/{id}", Field(row, "birimAdi"),
                Field(row, "esasNo"), Field(row, "kararNo"), Field(row, "kararTarihiStr"));
        }, hasMore: false);
    }

    private static (int? Year, long? Order) EmsalCitation(string? citation)
    {
        if (string.IsNullOrEmpty(citation))
            return (null, null);
        var separator = citation.IndexOf('/');
        return (int.Parse(citation.AsSpan(0, separator), CultureInfo.InvariantCulture),
            long.Parse(citation.AsSpan(separator + 1), CultureInfo.InvariantCulture));
    }

    private async Task<SearchPage> Kyb(SearchRequest input, Action authorize, CancellationToken token)
    {
        using var form = KybRequest("/arama", new { aranan = input.Query, arananKelime = input.Query });
        var result = await transport.Fetch(form, 128 * 1024, "public-form-response", token, authorize, RequiresKybVerification);
        if (!KybTable.IsMatch(Encoding.UTF8.GetString(result)))
        {
            throw Changed();
        }

        using var list = KybRequest("/aramalist", new
        {
            aranan = input.Query,
            arananKelime = input.Query,
            pageSize = PageSize,
            pageNumber = input.Page
        });
        var bytes = await transport.FetchFollowing(form.RequestUri!, list, MaxJsonBytes, "application/json", token,
            RequiresKybVerification);
        return Parse(bytes, input, root =>
        {
            var data = root.GetProperty("data");
            return (data.GetProperty("data"), data.GetProperty("recordsFiltered").GetInt32());
        }, row =>
        {
            var id = NumericId(row, "id");
            return Result(input.Source, id, $"{KybPortal}/getDokuman?id={id}", Field(row, "daire"),
                Field(row, "esasNo"), Field(row, "kararNo"), Field(row, "kararTarihi"));
        });
    }

    private static HttpRequestMessage KybRequest<T>(string path, T data)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, KybPortal + path) { Content = JsonContent.Create(new { data }) };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return request;
    }

    private static bool RequiresKybVerification(byte[] bytes)
    {
        var body = Encoding.UTF8.GetString(bytes);
        if (!body.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal))
        {
            return KybChallenge.IsMatch(body);
        }
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var message = Field(json.RootElement, "detailMessage");
            return message.Contains("DisplayCaptcha", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("reCaptchaTimeout", StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private SearchDocument Result(string source, string id, string url, string court, string docket, string decision, string date)
    {
        var title = string.Join(" · ", new[] { court, docket.Length == 0 ? "" : "E. " + docket,
            decision.Length == 0 ? "" : "K. " + decision }.Where(part => part.Length > 0));
        return new SearchDocument($"{source}:{id}", source, title.Length == 0 ? $"Karar kaydı {id}" : title,
            url, court, docket, decision, date, clock.GetUtcNow());
    }
}
