using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record SearchRequest(string Source, string Query, int Page, SearchFilters Filters)
{
    internal const int MaximumPage = 10;
    internal string LegislationType => Filters.LegislationType ?? "kanun";
    internal string SearchIn => Filters.SearchIn ?? "title";
    internal LawQuery? LawLocator => Source == "kanun" && LegislationType == "kanun" && SearchIn == "title"
        ? LawQuery.Parse(Query)
        : null;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static SearchRequest Parse(JsonElement input) => Parse(input, browserOnly: false);

    internal static SearchRequest Parse(JsonElement input, bool browserOnly)
    {
        RejectDuplicateFields(input);
        var wire = input.Deserialize<SearchInput>(Json) ?? throw Invalid();
        var query = wire.Query?.Trim();
        var source = wire.Source;
        var selected = source is null ? null : SearchSources.Find(source);
        if (!IsPublicQuery(wire.Query) && selected?.AcceptStructuredQuery?.Invoke(source!, wire.Query) != true)
            throw new ResearchFailure("invalid-query", "Genel bir kamu sorgusu girin. Sorgu kişisel veri içermemelidir.");

        var page = wire.Page ?? 1;
        if (source is null || (!browserOnly && selected is null) || page is < 1 or > MaximumPage)
            throw Invalid();

        var filters = wire.Filters ?? new SearchFilters();
        ValidateFilters(filters, source);
        if (browserOnly)
            return new(source, query!, page, filters);

        SearchSources.Validate(selected!, source, query!, page, filters);
        if (filters.LawNumber is not null && !selected!.AcceptsLawNumber)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.InvalidArticleSearch));

        return new(source, query!, page, filters with { Court = filters.Court?.Trim() });
    }

    internal static bool TryDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) &&
        IsSupportedDate(date);

    internal static bool IsSupportedDate(DateOnly date) => date.Year is >= 1800 and <= 2200;

    internal static bool IsPublicQuery(string? query) =>
        query is { Length: >= 1 and <= 160 } && !string.IsNullOrWhiteSpace(query) && !query.Any(char.IsControl) &&
        !Regex.IsMatch(query, @"\b[0-9]{11}\b|[^\s@]+@[^\s@]+\.[^\s@]+|(?:\+?90[ .-]?)?0?5[0-9]{2}[ .-]?[0-9]{3}[ .-]?[0-9]{2}[ .-]?[0-9]{2}");

    private static void ValidateFilters(SearchFilters filters, string source)
    {
        if (filters.SearchIn is not (null or "title" or "content" or StatuteTopic.Mode) ||
            filters.SearchIn == StatuteTopic.Mode && filters.LawNumber is null ||
            filters.LegislationType is { } type && LegislationCategory.Find(type) is null)
        {
            throw Invalid();
        }

        if (source != "kanun" && (filters.SearchIn is not null || filters.LegislationType is not null))
        {
            throw new ResearchFailure("unsupported-filter", "İçerik alanı ve mevzuat türü filtreleri Mevzuat aramasına aittir.");
        }

        if (filters.Court is { } court && (court.Length > 120 || court.Any(char.IsControl)) ||
            !ValidCitation(filters.EsasNo) || !ValidCitation(filters.KararNo) ||
            filters.Kind is not (null or "" or "decision" or "statute") ||
            filters.Language is { Length: > 0 } language && !Regex.IsMatch(language, @"\A[A-Z]{3}\z"))
        {
            throw Invalid();
        }

        ValidateDates(filters);

        if (source == "kanun" && new[] { filters.Court, filters.EsasNo, filters.KararNo, filters.From, filters.To }
            .Any(value => !string.IsNullOrWhiteSpace(value)))
        {
            throw new ResearchFailure("unsupported-filter", "Daire, esas, karar ve karar tarihi filtreleri karar kaynaklarına aittir.");
        }
    }

    private static void ValidateDates(SearchFilters filters)
    {
        if (filters.From is { Length: > 0 } && !TryDate(filters.From, out _) ||
            filters.To is { Length: > 0 } && !TryDate(filters.To, out _) ||
            filters.EffectiveOn is { Length: > 0 } && !TryDate(filters.EffectiveOn, out _) ||
            TryDate(filters.From, out var from) && TryDate(filters.To, out var to) && from > to)
        {
            throw Invalid();
        }
    }

    private static bool ValidCitation(string? value) => string.IsNullOrEmpty(value) ||
        value.Length <= 17 && Regex.IsMatch(value, @"\A[0-9]{4}/[0-9]{1,12}\z");

    private static void RejectDuplicateFields(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw Invalid();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in value.EnumerateObject())
        {
            if (!seen.Add(field.Name) || field.Value.ValueKind == JsonValueKind.Null)
            {
                throw Invalid();
            }

            if (field.Value.ValueKind == JsonValueKind.Object)
            {
                RejectDuplicateFields(field.Value);
            }
        }
    }

    private static ResearchFailure Invalid() => new("invalid-parameters", "Kamu araması parametreleri geçersiz.");
}
