using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class SwedishCaseSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new SwedishCaseSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        AcceptStructuredQuery: static (_, query) => IsPublicationId(query));

    internal const string Source = "sweden-case";
    private const string Scope = "swedish-court-publication-metadata";
    private const string MediaType = "application/json";
    private const int MaximumBytes = 2 * 1024 * 1024;

    internal static bool Supports(string? source) => source == Source;

    internal static bool IsPublicationId(string? query) =>
        query is { Length: 36 } && Guid.TryParseExact(query, "D", out var id) && id != Guid.Empty;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!IsPublicationId(query))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.SwedishCaseQuery));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.SwedishCaseFilters));
    }

    internal static Uri Address(Guid id) => new($"https://{OfficialBudgetHosts.SwedishCourtPublications}/api/v1/publiceringar/{id:D}");

    private static string PublicationAddress(Guid group, string courtCode) =>
        $"https://{OfficialBudgetHosts.SwedishCourtPublications}/sok/publicering/{group:D}?domstolskod={courtCode}";

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var id = Guid.ParseExact(request.Query, "D");
        using var message = new HttpRequestMessage(HttpMethod.Get, Address(id));
        message.Headers.Accept.ParseAdd(MediaType);
        var bytes = await transport.Fetch(message, MaximumBytes, MediaType, cancellation, authorize);
        var result = Parse(bytes, id, clock.GetUtcNow());
        return new([result], 1, 1, SearchScope: Scope, HasMore: false);
    }

    internal static SearchDocument Parse(byte[] bytes, Guid requestedId, DateTimeOffset observedAt)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var item = document.RootElement;
            var decisionDate = Text(item, "avgorandedatum");
            var court = Field(item, "domstol");
            var courtName = Text(court, "domstolNamn");
            var courtCode = Text(court, "domstolKod");
            if (!Guid.TryParseExact(Text(item, "id"), "D", out var id) || id != requestedId ||
                !Guid.TryParseExact(Text(item, "gruppKorrelationsnummer"), "D", out var groupId) || groupId == Guid.Empty ||
                !DateOnly.TryParseExact(decisionDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                courtName.Length is < 1 or > 100 || courtName.Any(char.IsControl) || courtCode.Length is < 2 or > 12 ||
                !courtCode.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c)))
                throw Changed();

            var docket = ReadDocket(item);
            var ecli = Text(item, "ecliNummer");
            if (ecli.Length != 0 && (!EcliPattern().IsMatch(ecli) || ecli.Split(':')[3] != date.Year.ToString("D4", CultureInfo.InvariantCulture)))
                throw Changed();

            var details = new Dictionary<string, string>
            {
                ["proof"] = "official-sweden-court-json",
                ["country"] = "SE",
                ["courtCode"] = courtCode,
                ["publisher"] = "Domstolsverket",
                ["publicationId"] = id.ToString("D"),
                ["publicationStatus"] = "metadata-only"
            };
            if (ecli.Length != 0)
                details["ecli"] = ecli;

            return new($"{Source}:{id:D}", Source, $"{courtName} · {docket}", PublicationAddress(groupId, courtCode),
                courtName, docket, id.ToString("D"), decisionDate, observedAt) { Details = details };
        }
        catch (JsonException)
        {
            throw Changed();
        }
    }

    private static string ReadDocket(JsonElement item)
    {
        var list = Field(item, "malNummerLista");
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() is < 1 or > 20)
            throw Changed();
        var values = list.EnumerateArray().Select(DocketText).ToArray();
        return string.Join(", ", values.Distinct(StringComparer.Ordinal));
    }

    private static string DocketText(JsonElement value)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
        return text is not null && DocketPattern().IsMatch(text) ? text : throw Changed();
    }

    private static JsonElement Field(JsonElement element, string key) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var value) ? value : default;

    private static string Text(JsonElement element, string key) => Field(element, key) is { ValueKind: JsonValueKind.String } value
        ? value.GetString()?.Trim() ?? "" : "";

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.SwedishCaseResponse));

    [GeneratedRegex(@"\A(?:[A-ZÅÄÖ]{1,4} )?[0-9]{1,9}-[0-9]{2,4}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocketPattern();

    [GeneratedRegex(@"\AECLI:SE:[A-Z0-9]{1,7}:[0-9]{4}:[A-Z0-9.]{1,25}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EcliPattern();
}
