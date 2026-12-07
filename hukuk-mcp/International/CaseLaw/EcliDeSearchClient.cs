using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class EcliDeSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new EcliDeSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "ecli-de";
    private const string Scope = "german-ecli-metadata";
    private const string MediaType = "application/json";
    private const string DecisionPath = "/v1/rechtsprechung";
    private const int MaxBytes = 256 * 1024;
    private static readonly Regex Ecli = new(@"\AECLI:DE:[A-Z0-9]{1,7}:[0-9]{4}:[A-Z0-9.]{1,25}\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!query.All(char.IsAscii) || !Ecli.IsMatch(query))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliDeQuery));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EcliDeFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var address = MetadataAddress(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, address);
        message.Headers.Accept.ParseAdd(MediaType);
        var response = await transport.Fetch(message, MaxBytes, MediaType, cancellation, authorize);
        return Parse(response, request.Query, clock.GetUtcNow());
    }

    internal static Uri MetadataAddress(string identifier) =>
        new($"https://{OfficialBudgetHosts.GermanFederalLaw}{DecisionPath}?ecli={Uri.EscapeDataString(identifier)}&size=2&pageIndex=0");

    internal static SearchPage Parse(byte[] response, string identifier, DateTimeOffset observedAt)
    {
        try
        {
            using var json = JsonDocument.Parse(response);
            var collection = json.RootElement;
            if (Read(collection, "@type") != "hydra:Collection" ||
                !collection.TryGetProperty("totalItems", out var total) || total.ValueKind != JsonValueKind.Number ||
                !total.TryGetInt32(out var count) || count is < 0 or > 1 ||
                !collection.TryGetProperty("member", out var members) || members.ValueKind != JsonValueKind.Array ||
                members.GetArrayLength() != count)
                throw Changed();
            if (count == 0)
                return new([], 0, 1, SearchScope: Scope, HasMore: false);

            var member = members[0];
            if (member.ValueKind != JsonValueKind.Object || !member.TryGetProperty("item", out var item))
                throw Changed();
            var document = Decision(item, identifier, observedAt);
            return new([document], 1, 1, SearchScope: Scope, HasMore: false);
        }
        catch (JsonException)
        {
            throw Changed();
        }
    }

    private static SearchDocument Decision(JsonElement item, string requested, DateTimeOffset observedAt)
    {
        var ecli = Read(item, "ecli");
        var documentNumber = Read(item, "documentNumber");
        var date = Read(item, "decisionDate");
        var court = Read(item, "courtName");
        if (!ecli.Equals(requested, StringComparison.OrdinalIgnoreCase) || !Ecli.IsMatch(ecli) ||
            documentNumber.Length is < 1 or > 40 || !documentNumber.All(char.IsAsciiLetterOrDigit) ||
            !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ||
            !date.AsSpan(0, 4).SequenceEqual(ecli.Split(':')[3]) || court.Length == 0)
            throw Changed();

        var title = Read(item, "titleLine");
        var docket = Dockets(item);
        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-ecli-de-json",
            ["ecli"] = ecli,
            ["country"] = "DE",
            ["publisher"] = "Rechtsinformationen des Bundes",
            ["documentNumber"] = documentNumber,
            ["documentKind"] = Read(item, "documentType"),
            ["language"] = Read(item, "inLanguage"),
            ["publicationStatus"] = "metadata-only",
            ["coverage"] = "federal-portal-test-phase"
        };
        var address = $"https://{OfficialBudgetHosts.GermanFederalLaw}{DecisionPath}/{documentNumber}.html";
        return new($"{Source}:{ecli}", Source, title.Length == 0 ? $"{ecli} · {court}" : title,
            address, court, docket, ecli, date, observedAt) { Details = details };
    }

    private static string Read(JsonElement row, string key) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim() ?? "" : "";

    private static string Dockets(JsonElement item)
    {
        if (!item.TryGetProperty("fileNumbers", out var numbers) || numbers.ValueKind != JsonValueKind.Array)
            throw Changed();
        return string.Join("; ", numbers.EnumerateArray().Where(number => number.ValueKind == JsonValueKind.String)
            .Select(number => number.GetString()?.Trim()).Where(number => !string.IsNullOrEmpty(number)));
    }

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.EcliDeResponse));
}
