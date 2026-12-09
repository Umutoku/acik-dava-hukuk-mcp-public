using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class ProcurementPortalClient(OfficialTransport transport, TimeProvider clock)
{
    private const string List = "list";
    private const string Name = "idareAdi";
    private const string TenderName = "ihaleAdi";
    private const string Identifier = "id";
    private const string Registration = "ikn";
    private const string Decision = "kararNo";
    private const string BoardDate = "kararTarihi";
    private const string NoticeType = "ilanTip";
    private const string NoticeDate = "ilanTarihi";
    private const string PreciseSearch = "GirdigimGibi";
    private const string Notice = "1";
    private const int PageSize = 10;
    private const int MaximumBytes = 4 * 1024 * 1024;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal async Task<SearchPage> FindBoard(SearchRequest input, Action authorize, CancellationToken token)
    {
        var number = input.Query.ToUpperInvariant();
        var category = number.Split('/')[1].Split('.', '-')[0];
        var suffix = category is "MK" or "DK" ? Turkish.TextInfo.ToTitleCase(category.ToLowerInvariant()) : "";
        var wrapper = "sorgulaKurulKararlari" + suffix;
        var endpoint = ProcurementSources.BoardService + suffix;
        var criteria = new[] { new { key = "KararNo", value = number } };
        var body = new Dictionary<string, object> { [wrapper] = new { keyValuePairs = new { keyValueOfstringanyType = criteria } } };
        using var request = PublicPost(endpoint, ProcurementSources.BoardPortal, body);
        var bytes = await transport.Fetch(request, MaximumBytes, ProcurementSources.Json, token, authorize);
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var result = Property(Property(json.RootElement, wrapper + "Response"), wrapper + "Result");
            var groups = Property(result, "kurulKararTutanakDetayListesi");
            var records = new List<SearchDocument>();
            foreach (var group in groups.EnumerateArray())
            {
                foreach (var row in Property(group, "kurulKararTutanakDetayi").EnumerateArray())
                {
                    if (!string.Equals(ReadField(row, Decision), number, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var date = ReadDate(ReadField(row, BoardDate));
                    if (date.Length == 0)
                        throw ChangedResponse();
                    var docket = ReadField(row, "iKN");
                    var subject = ReadField(row, "basvuruKonusu");
                    var authority = ReadField(row, Name);
                    var details = new Dictionary<string, string> { [Name] = authority, ["subject"] = subject,
                        ["linkScope"] = "portal-search" };
                    var link = suffix switch
                    {
                        "Mk" => ProcurementSources.BoardPortal + "?step=2&mahkemeKararNo=" + Uri.EscapeDataString(number),
                        "Dk" => ProcurementSources.BoardPortal + "?step=1",
                        _ => ProcurementSources.BoardPortal
                    };
                    records.Add(new SearchDocument($"{input.Source}:{number}", input.Source,
                        subject.Length == 0 ? number : subject, link, authority, docket, number, date, clock.GetUtcNow())
                        { Details = details });
                }
            }
            if (records.Count == 0)
                return new SearchPage([], 0, 1, SearchScope: input.Source);

            var first = records[0];
            if (records.All(record => record.EsasNo == first.EsasNo))
                first = first with { NextAction = ProcurementHandoffs.Tender(first.EsasNo) };
            return new SearchPage([first], 1, 1, SearchScope: input.Source);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw ChangedResponse();
        }
    }

    internal async Task<SearchPage> FindTender(SearchRequest input, Action authorize, CancellationToken token)
    {
        var parts = input.Query.Split('/');
        var link = ProcurementSources.TenderPortal + "/" + string.Join('_', parts);
        using var search = PublicPost(ProcurementSources.TenderService, link, new
        {
            iknYili = int.Parse(parts[0], CultureInfo.InvariantCulture),
            iknSayi = int.Parse(parts[1], CultureInfo.InvariantCulture),
            paginationSkip = 0, paginationTake = PageSize, searchType = PreciseSearch
        });
        var data = await transport.Fetch(search, MaximumBytes, ProcurementSources.Json, token, authorize);
        try
        {
            using var json = JsonDocument.Parse(data);
            var list = Property(json.RootElement, List);
            var matches = list.EnumerateArray().Where(row => ReadField(row, Registration) == input.Query).ToArray();
            if (matches.Length == 0)
                return new SearchPage([], 0, PageSize, SearchScope: input.Source);
            if (matches.Length != 1 || !long.TryParse(ReadField(matches[0], Identifier), NumberStyles.None,
                CultureInfo.InvariantCulture, out var identity) || identity <= 0)
                throw ChangedResponse();

            var row = matches[0];
            using var notices = PublicPost(ProcurementSources.NoticeService, link, new { ihaleId = identity });
            var response = await transport.FetchFollowing(search.RequestUri!, notices, MaximumBytes, ProcurementSources.Json, token);
            using var documents = JsonDocument.Parse(response);
            var results = new List<SearchDocument>();
            var title = ReadField(row, TenderName);
            var authority = ReadField(row, Name);
            foreach (var item in Property(documents.RootElement, List).EnumerateArray())
            {
                if (ReadField(item, NoticeType) != Notice)
                    continue;
                var date = ReadDate(ReadField(item, NoticeDate));
                var id = ReadField(item, Identifier);
                if (date.Length == 0 || id.Length == 0 || !id.All(char.IsAsciiDigit))
                    throw ChangedResponse();
                var details = new Dictionary<string, string> { ["noticeDate"] = date, ["noticeId"] = id,
                    ["noticeType"] = ReadField(item, "ilanTipAciklama"), [Name] = authority,
                    ["tenderDate"] = ReadDate(ReadField(row, "ihaleTarihi")) };
                results.Add(new SearchDocument($"{input.Source}:{input.Query}:{id}", input.Source,
                    title.Length == 0 ? input.Query : title, link, authority, input.Query, "", date, clock.GetUtcNow())
                    { Details = details, NextAction = ProcurementHandoffs.Bulletin(input.Query, date) });
            }
            return new SearchPage(results, results.Count, PageSize, SearchScope: input.Source, HasMore: false);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw ChangedResponse();
        }
    }

    private static HttpRequestMessage PublicPost<T>(string address, string referrer, T body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = JsonContent.Create(body) };
        request.Headers.Referrer = new Uri(referrer);
        request.Headers.Add(ProcurementSources.VersionHeader, ProcurementSources.Version);
        request.Headers.Accept.ParseAdd(ProcurementSources.Json);
        return request;
    }

    private static JsonElement Property(JsonElement parent, string key) =>
        parent.TryGetProperty(key, out var value) ? value : parent.GetProperty(char.ToUpperInvariant(key[0]) + key[1..]);

    private static string ReadField(JsonElement item, string key)
    {
        if (!item.TryGetProperty(key, out var field) && !item.TryGetProperty(char.ToUpperInvariant(key[0]) + key[1..], out field))
            return "";
        var value = field.ValueKind switch { JsonValueKind.String => field.GetString() ?? "", JsonValueKind.Number => field.GetRawText(), _ => "" };
        return value[..Math.Min(value.Length, 350)].Trim();
    }

    private static string ReadDate(string text) =>
        text.Length >= 10 && DateOnly.TryParseExact(text[..10], ["yyyy-MM-dd", "dd.MM.yyyy"], Turkish, DateTimeStyles.None, out var day)
            ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

    private static ResearchFailure ChangedResponse() => new("source-changed", ResearchMessages.Get(ResearchMessages.ProcurementResponse));
}
