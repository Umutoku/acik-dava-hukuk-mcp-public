using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class EcliAtSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new EcliAtSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "ecli-at";
    private const string Scope = "austrian-vwgh-ecli-metadata";
    private const string Path = "/ris/api/v2.6/Judikatur";
    private const string MediaType = "application/json";
    private const string Application = "Vwgh";
    private const string CourtName = "Verwaltungsgerichtshof (VwGH)";
    private const string Publisher = "Bundeskanzleramt, Rechtsinformationssystem des Bundes (RIS)";
    private const string License = "https://creativecommons.org/licenses/by/4.0/";
    private const string PublicationOrigin = "https://ogd.ris.bka.gv.at";
    private const int PageSize = 10;
    private const int MaxBytes = 512 * 1024;

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        ReadIdentifier(query);
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EcliAtFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var identifier = ReadIdentifier(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, SearchAddress(identifier));
        message.Headers.Accept.ParseAdd(MediaType);
        var response = await transport.Fetch(message, MaxBytes, MediaType, cancellation, authorize);
        return Parse(response, identifier, clock.GetUtcNow());
    }

    internal static Uri SearchAddress(string query) => SearchAddress(ReadIdentifier(query));

    private static Uri SearchAddress(Identifier identifier)
    {
        var flag = identifier.IsDecisionText ? "DokumenttypSucheInEntscheidungstexten" : "DokumenttypSucheInRechtssaetzen";
        return new($"https://{OfficialBudgetHosts.AustrianRisData}{Path}?Applikation={Application}&Geschaeftszahl={Uri.EscapeDataString(identifier.Docket)}" +
            $"&EntscheidungsdatumVon={identifier.Year}-01-01&EntscheidungsdatumBis={identifier.Year}-12-31&{flag}=true&DokumenteProSeite=Ten&Seitennummer=1");
    }

    internal static SearchPage Parse(byte[] response, string query, DateTimeOffset retrievedAt) =>
        Parse(response, ReadIdentifier(query), retrievedAt);

    private static SearchPage Parse(byte[] response, Identifier identifier, DateTimeOffset retrievedAt)
    {
        try
        {
            using var json = JsonDocument.Parse(response);
            var envelope = Read(Read(json.RootElement, "OgdSearchResult"), "OgdDocumentResults");
            var hits = Read(envelope, "Hits");
            if (Text(hits, "@pageNumber") != "1" || Text(hits, "@pageSize") != "10" ||
                !int.TryParse(Text(hits, "#text"), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
                throw Changed();

            var rows = Items(Read(envelope, "OgdDocumentReference"), JsonValueKind.Object).ToArray();
            if (rows.Length != Math.Min(count, PageSize))
                throw Changed();

            var matches = rows.Select(row => Read(Read(row, "Data"), "Metadaten"))
                .Where(row => Text(Read(row, "Judikatur"), "EuropeanCaseLawIdentifier") == identifier.Value)
                .ToArray();
            if (matches.Length > 1)
                throw Changed();
            if (count > PageSize)
                return new([], 0, 1, SearchScope: Scope, TotalKnown: false, HasMore: false,
                    IncompleteReason: ResearchMessages.Get(ResearchMessages.EcliAtCandidateLimit));
            return matches.Length == 0
                ? new([], 0, 1, SearchScope: Scope, HasMore: false)
                : new([Decision(matches[0], identifier, retrievedAt)], 1, 1, SearchScope: Scope, HasMore: false);
        }
        catch (JsonException)
        {
            throw Changed();
        }
    }

    private static SearchDocument Decision(JsonElement metadata, Identifier identifier, DateTimeOffset retrievedAt)
    {
        var technical = Read(metadata, "Technisch");
        var publication = Read(metadata, "Allgemein");
        var judgment = Read(metadata, "Judikatur");
        var court = Read(judgment, "Vwgh");
        var documentId = Text(technical, "ID");
        var date = Text(judgment, "Entscheidungsdatum");
        var documentKind = identifier.IsDecisionText ? "Text" : "Rechtssatz";
        var docketNumbers = Items(Read(Read(judgment, "Geschaeftszahl"), "item"), JsonValueKind.String);
        if (Text(technical, "Applikation") != Application || Text(technical, "Organ") != CourtName ||
            Text(court, "Gericht") != CourtName || Text(judgment, "Dokumenttyp") != documentKind ||
            !docketNumbers.Any(docket => string.Equals(docket.GetString()?.Trim(), identifier.Docket, StringComparison.OrdinalIgnoreCase)) ||
            !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateValue) ||
            !date.StartsWith(identifier.Year + "-", StringComparison.Ordinal) ||
            !DocumentId().IsMatch(documentId))
            throw Changed();

        var idPrefix = identifier.IsDecisionText ? "JWT_" : "JWR_";
        var dateAndSuffix = $"_{dateValue.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}{identifier.Suffix}";
        var uri = $"{PublicationOrigin}/Dokument.wxe?Abfrage={Application}&Dokumentnummer={documentId}";
        if (!documentId.StartsWith(idPrefix, StringComparison.Ordinal) || !documentId.EndsWith(dateAndSuffix, StringComparison.Ordinal) ||
            Text(publication, "DokumentUrl") != uri)
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-ecli-at-ris-json",
            ["ecli"] = identifier.Value,
            ["country"] = "AT",
            ["publisher"] = Publisher,
            ["sourceLicense"] = License,
            ["documentNumber"] = documentId,
            ["documentKind"] = documentKind,
            ["decisionKind"] = Text(court, "Entscheidungsart"),
            ["publicationStatus"] = "metadata-only"
        };
        var published = Text(publication, "Veroeffentlicht");
        if (DateOnly.TryParseExact(published, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            details["publishedOn"] = published;

        return new($"{Source}:{identifier.Value}", Source, $"{CourtName} · {identifier.Docket}", uri,
            CourtName, identifier.Docket, identifier.Value, date, retrievedAt) { Details = details };
    }

    private static Identifier ReadIdentifier(string query)
    {
        var normalized = query.ToUpperInvariant();
        var match = Ecli().Match(normalized);
        if (!query.All(char.IsAscii) || !match.Success)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliAtQuery));

        // The filing year is in the docket. The publication ECLI has a separate decision year.
        var docket = $"{(match.Groups["series"].Value == "RA" ? "Ra" : "Ro")} {match.Groups["fileYear"].Value}/{match.Groups["division"].Value}/{match.Groups["sequence"].Value}";
        return new(normalized, docket, match.Groups["year"].Value, match.Groups["suffix"].Value);
    }

    private static JsonElement Read(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) ? value : default;

    private static string Text(JsonElement row, string name)
    {
        var value = Read(row, name);
        return value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() ?? "" : "";
    }

    private static IEnumerable<JsonElement> Items(JsonElement value, JsonValueKind kind) => value.ValueKind switch
    {
        JsonValueKind.Array => value.EnumerateArray().Where(item => item.ValueKind == kind),
        _ when value.ValueKind == kind => [value],
        _ => []
    };

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.EcliAtResponse));

    private sealed record Identifier(string Value, string Docket, string Year, string Suffix)
    {
        internal bool IsDecisionText => Suffix.EndsWith("00", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\AECLI:AT:VWGH:(?<year>[12][0-9]{3}):(?<series>RA|RO)(?<fileYear>[12][0-9]{3})(?<division>[0-9]{2})(?<sequence>[0-9]{4})\.(?<suffix>[A-Z][0-9]{2})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Ecli();

    [GeneratedRegex(@"\AJW[TR]_[0-9]{10}_[0-9]{8}[A-Z][0-9]{2}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentId();
}
