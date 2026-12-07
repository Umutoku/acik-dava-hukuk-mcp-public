using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.EuropeanPublicationSearchClient;

namespace AcikDava.HukukMcp;

internal static partial class TedPublicationSearch
{
    private const string Endpoint = "https://" + OfficialBudgetHosts.TedApi + "/v3/notices/search";
    private const string NoticePortal = "https://ted.europa.eu/en/notice/-/detail/";
    private const string Reuse = "https://ted.europa.eu/en/legal-notice";
    private const string Scope = "ted-oj-s-notices";
    private const string NumberField = "publication-number";
    private const string DateField = "publication-date";
    private const string CpvField = "classification-cpv";
    private const string CountryField = "place-of-performance";
    private const string TypeField = "notice-type";
    private const string TitleField = "notice-title";
    private const int PageSize = 10;
    private static readonly string[] RequestedFields = [NumberField, DateField, CpvField, CountryField, TypeField, TitleField];

    [GeneratedRegex(@"\A[0-9]{1,7}-[12][0-9]{3}\z")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"\A[0-9]{8}\z")]
    private static partial Regex CpvPattern();

    [GeneratedRegex(@"\A[A-Z]{3}\z")]
    private static partial Regex CountryPattern();

    [GeneratedRegex(@"\A[a-z][a-z0-9]{0,14}(?:-[a-z0-9]{1,15}){0,3}\z")]
    private static partial Regex TypePattern();

    [GeneratedRegex(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}(?:Z|[+-][0-9]{2}:[0-9]{2})?\z")]
    private static partial Regex LocalDatePattern();

    internal sealed record Locator(string? Number, string? Cpv, string? Country, string? Type, DateOnly? From, DateOnly? To)
    {
        internal string ExpertQuery()
        {
            var clauses = new List<string>();
            if (Number is not null) clauses.Add(NumberField + " = " + Number);
            if (Cpv is not null) clauses.Add(CpvField + " = " + Cpv);
            if (Country is not null) clauses.Add(CountryField + " = " + Country);
            if (Type is not null) clauses.Add(TypeField + " = " + Type);
            if (From is { } start && start == To)
                clauses.Add(DateField + " = " + Format(start));
            else
            {
                if (From is { } from) clauses.Add(DateField + " >= " + Format(from));
                if (To is { } to) clauses.Add(DateField + " <= " + Format(to));
            }
            return string.Join(" AND ", clauses);
        }

        private static string Format(DateOnly value) => value.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    }

    internal static Locator ParseQuery(string query, SearchFilters filters)
    {
        var parts = query.Split('|', StringSplitOptions.TrimEntries);
        if (parts.Length > 4) throw InvalidQuery();

        string? number = null, cpv = null, country = null, type = null;
        if (parts is not ["*"])
        {
            foreach (var part in parts)
            {
                var tokens = part.Split(':', 2, StringSplitOptions.TrimEntries);
                var key = tokens.Length == 2 ? tokens[0] : "pubno";
                var value = tokens[^1];
                switch (key)
                {
                    case "pubno" when number is null && NumberPattern().IsMatch(value): number = value; break;
                    case "cpv" when cpv is null && CpvPattern().IsMatch(value): cpv = value; break;
                    case "country" when country is null && CountryPattern().IsMatch(value.ToUpperInvariant()):
                        country = value.ToUpperInvariant(); break;
                    case "type" when type is null && TypePattern().IsMatch(value): type = value; break;
                    default: throw InvalidQuery();
                }
            }
        }

        DateOnly? from = SearchRequest.TryDate(filters.From, out var start) ? start : null;
        DateOnly? to = SearchRequest.TryDate(filters.To, out var end) ? end : null;
        if (parts is ["*"] && (from is null || to is null) || from > to)
            throw InvalidQuery();

        return new(number, cpv, country, type, from, to);
    }

    internal static async Task<SearchPage> Search(
        OfficialTransport transport, TimeProvider clock, SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var locator = ParseQuery(request.Query, request.Filters);
        using var message = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new
            {
                query = locator.ExpertQuery(),
                fields = RequestedFields,
                page = request.Page,
                limit = PageSize,
                scope = "ALL",
                checkQuerySyntax = false,
                paginationMode = "PAGE_NUMBER"
            })
        };
        message.Headers.Accept.ParseAdd("application/json");
        var json = await transport.Fetch(message, 512 * 1024, "application/json", cancellation, authorize);
        return ReadNotices(locator, json, request.Page, clock.GetUtcNow());
    }

    internal static SearchPage ReadNotices(Locator locator, byte[] bytes, int page, DateTimeOffset retrieved)
    {
        try
        {
            using var payload = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 20 });
            var root = payload.RootElement;
            if (root.GetProperty("timedOut").GetBoolean())
                throw new ResearchFailure("timeout", ResearchMessages.Get(ResearchMessages.SourceTimeout));

            var notices = root.GetProperty("notices");
            var total = root.GetProperty("totalNoticeCount").GetInt32();
            if (notices.GetArrayLength() > PageSize || total < notices.GetArrayLength()) throw Changed();

            var documents = notices.EnumerateArray().Select(row => ReadNotice(locator, row, retrieved)).ToArray();
            if (documents.DistinctBy(document => document.Id).Count() != documents.Length) throw Changed();
            return new(documents, total, PageSize, SearchScope: Scope, HasMore: total > page * PageSize);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw Changed();
        }
    }

    private static SearchDocument ReadNotice(Locator locator, JsonElement row, DateTimeOffset retrieved)
    {
        var number = row.GetProperty(NumberField).GetString() ?? throw Changed();
        var dateRaw = row.GetProperty(DateField).GetString() ?? throw Changed();
        var type = row.GetProperty(TypeField).GetString() ?? throw Changed();
        if (!NumberPattern().IsMatch(number) || !LocalDatePattern().IsMatch(dateRaw) || !TypePattern().IsMatch(type) ||
            !SearchRequest.TryDate(dateRaw[..10], out var date) || number[^4..] != dateRaw[..4])
            throw Changed();

        var cpvs = Values(row, CpvField, CpvPattern());
        var countries = Values(row, CountryField, CountryPattern());
        if (locator.Number is { } requestedNumber && number != requestedNumber ||
            locator.Cpv is { } cpv && !cpvs.Contains(cpv) ||
            locator.Country is { } country && !countries.Contains(country) ||
            locator.Type is { } requestedType && type != requestedType ||
            date < locator.From || date > locator.To)
            throw DifferentIdentity();

        var (title, language) = NoticeTitle(row, number);
        return new(TedSource + ":" + number, TedSource, title, NoticePortal + number, Publisher, "", number,
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), retrieved)
        {
            Details = new Dictionary<string, string>
            {
                ["documentKind"] = "eu-procurement-notice",
                ["publicationNumber"] = number,
                ["cpv"] = string.Join(",", cpvs),
                ["countryOfPerformance"] = string.Join(",", countries),
                ["noticeType"] = type,
                ["language"] = language,
                ["proof"] = "ted-public-notice-api",
                ["reuse"] = Reuse
            }
        };
    }

    private static string[] Values(JsonElement row, string field, Regex accepted)
    {
        if (!row.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null) return [];
        var values = value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Select(entry => entry.GetString()).ToArray()
            : [value.GetString()];
        if (values.Any(entry => entry is null || !accepted.IsMatch(entry))) throw Changed();
        return values.OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    private static (string Title, string Language) NoticeTitle(JsonElement row, string number)
    {
        if (!row.TryGetProperty(TitleField, out var labels) || labels.ValueKind == JsonValueKind.Null)
            return (number, "");
        var label = labels.TryGetProperty("eng", out var english) ? english.GetString() : null;
        if (label is { Length: > 0 and <= 1500 } && !label.Any(char.IsControl)) return (label, "ENG");
        foreach (var alternative in labels.EnumerateObject())
        {
            var value = alternative.Value.GetString();
            if (value is { Length: > 0 and <= 1500 } && !value.Any(char.IsControl) &&
                CountryPattern().IsMatch(alternative.Name.ToUpperInvariant()))
                return (value, alternative.Name.ToUpperInvariant());
        }
        return (number, "");
    }
}
