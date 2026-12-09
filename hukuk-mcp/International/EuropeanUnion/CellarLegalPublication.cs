using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using static AcikDava.HukukMcp.EuropeanPublicationSearchClient;

namespace AcikDava.HukukMcp;

internal static partial class CellarLegalPublication
{
    private const string MediaType = "application/xhtml+xml";
    private const string GraphMediaType = "application/sparql-results+json";
    private const string EliHost = "data.europa.eu";
    private const string Scope = "cellar-official-legislation-text";
    private const string Reuse = "https://eur-lex.europa.eu/content/legal-notice/legal-notice.html?locale=en";
    private const int MaximumTextLength = 24000;
    private static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>
    {
        ["BUL"] = "BG", ["CES"] = "CS", ["DAN"] = "DA", ["DEU"] = "DE", ["ELL"] = "EL", ["ENG"] = "EN",
        ["EST"] = "ET", ["FIN"] = "FI", ["FRA"] = "FR", ["GLE"] = "GA", ["HRV"] = "HR", ["HUN"] = "HU",
        ["ITA"] = "IT", ["LAV"] = "LV", ["LIT"] = "LT", ["MLT"] = "MT", ["NLD"] = "NL", ["POL"] = "PL",
        ["POR"] = "PT", ["RON"] = "RO", ["SLK"] = "SK", ["SLV"] = "SL", ["SPA"] = "ES", ["SWE"] = "SV"
    };

    [GeneratedRegex(@"\A(?:(?<original>3[0-9]{4}[RLD][0-9]{4})|(?<consolidated>0[0-9]{4}[RLD][0-9]{4})-(?<version>[0-9]{8}))\z")]
    private static partial Regex CelexPattern();

    [GeneratedRegex(@"\A(?<kind>reg|dir|dec)/(?<year>[12][0-9]{3})/(?<number>[1-9][0-9]{0,3})/(?<edition>oj|[0-9]{4}-[0-9]{2}-[0-9]{2})\z")]
    private static partial Regex EliPattern();

    [GeneratedRegex(@"\A/resource/cellar/[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\.[0-9]{4}\.[0-9]{2}/DOC_1\z")]
    private static partial Regex ItemPathPattern();

    internal sealed record Locator(string Celex, string? EliPath, string Language, string LanguageDisplay, string? Version);

    internal sealed record Publication(Uri Item, string Title, string Date, string? Eli);

    internal static Locator ParseQuery(string query)
    {
        var parts = query.Split('|', StringSplitOptions.TrimEntries);
        if (parts.Length is < 1 or > 2)
            throw InvalidQuery();

        var language = parts.Length == 2 ? parts[1].ToUpperInvariant() : "ENG";
        if (!Languages.TryGetValue(language, out var display))
            throw InvalidQuery();

        var id = parts[0];
        if (id.StartsWith("CELEX:", StringComparison.OrdinalIgnoreCase))
            id = id["CELEX:".Length..].Trim();
        var celex = id.ToUpperInvariant();
        var match = CelexPattern().Match(celex);
        if (match.Success)
        {
            var version = match.Groups["version"].Value;
            if (version.Length == 0) return new(celex, null, language, display, null);
            if (!DateOnly.TryParseExact(version, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                throw InvalidQuery();
            return new(celex, null, language, display, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        foreach (var prefix in new[] { "https://data.europa.eu/eli/", "https://eur-lex.europa.eu/eli/", "eli/" })
        {
            if (id.StartsWith(prefix, StringComparison.Ordinal))
            {
                id = id[prefix.Length..];
                break;
            }
        }

        match = EliPattern().Match(id);
        if (!match.Success) throw InvalidQuery();
        var edition = match.Groups["edition"].Value;
        var type = match.Groups["kind"].Value switch { "reg" => "R", "dir" => "L", _ => "D" };
        var number = match.Groups["number"].Value.PadLeft(4, '0');
        var stem = match.Groups["year"].Value + type + number;
        if (edition == "oj") return new("3" + stem, id, language, display, null);
        if (!SearchRequest.TryDate(edition, out var dated)) throw InvalidQuery();
        return new("0" + stem + "-" + dated.ToString("yyyyMMdd", CultureInfo.InvariantCulture), id, language, display, edition);
    }

    internal static Uri GraphAddress(Locator locator)
    {
        var cell = CellarAddresses.CellarResource;
        var query = $$"""
            PREFIX cdm: <http://publications.europa.eu/ontology/cdm#>
            PREFIX owl: <http://www.w3.org/2002/07/owl#>
            SELECT DISTINCT ?celex ?lang ?date ?title ?eli ?item WHERE {
              VALUES ?celex { <{{cell}}celex/{{locator.Celex}}> }
              VALUES ?lang { <{{cell}}authority/language/{{locator.Language}}> }
              ?work owl:sameAs ?celex; cdm:work_date_document ?date .
              ?expression cdm:expression_belongs_to_work ?work;
                cdm:expression_uses_language ?lang; cdm:expression_title ?title .
              OPTIONAL { ?work cdm:resource_legal_eli ?eli . }
              ?manifestation cdm:manifestation_manifests_expression ?expression; cdm:manifestation_type ?format .
              ?item cdm:item_belongs_to_manifestation ?manifestation .
              FILTER (STR(?format) = "xhtml")
            }
            ORDER BY ?item ?eli ?title
            LIMIT 8
            """;
        return new Uri(CellarAddresses.CellarEndpoint + "?query=" + Uri.EscapeDataString(query));
    }

    internal static async Task<SearchPage> Search(
        OfficialTransport transport, TimeProvider clock, SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var locator = ParseQuery(request.Query);
        var graph = GraphAddress(locator);
        using var metadataRequest = new HttpRequestMessage(HttpMethod.Get, graph);
        metadataRequest.Headers.Accept.ParseAdd(GraphMediaType);
        var bytes = await transport.Fetch(metadataRequest, 128 * 1024, GraphMediaType, cancellation, authorize);
        var item = ReadPublication(locator, bytes);
        if (item is null) return new([], 0, 1, SearchScope: Scope);

        using var textRequest = new HttpRequestMessage(HttpMethod.Get, item.Item);
        textRequest.Headers.Accept.ParseAdd(MediaType);
        var textBytes = await transport.FetchFollowing(graph, textRequest, 8 * 1024 * 1024, MediaType, cancellation);
        return new([ReadText(locator, item, textBytes, clock.GetUtcNow(), cancellation)], 1, 1, SearchScope: Scope);
    }

    internal static Publication? ReadPublication(Locator locator, byte[] bytes)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 12 });
            var rows = json.RootElement.GetProperty("results").GetProperty("bindings");
            if (rows.GetArrayLength() == 0) return null;
            var publications = rows.EnumerateArray().Select(row => ParseRow(locator, row)).Distinct().ToArray();
            return publications.Length == 1 ? publications[0] : throw Changed();
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Changed();
        }
    }

    private static Publication ParseRow(Locator locator, JsonElement row)
    {
        var cell = CellarAddresses.CellarResource;
        if (Field(row, "celex", "uri") != cell + "celex/" + locator.Celex ||
            Field(row, "lang", "uri") != cell + "authority/language/" + locator.Language)
            throw DifferentIdentity();

        var date = Field(row, "date", "literal");
        if (!SearchRequest.TryDate(date, out _) || locator.Version is { } version && version != date)
            throw DifferentIdentity();

        var title = Whitespace().Replace(Field(row, "title", "literal").Trim(), " ");
        if (title.Length is < 3 or > 2000 || title.Any(char.IsControl))
            throw Changed();

        var eli = row.TryGetProperty("eli", out _) ? CheckedEli(locator, Field(row, "eli", "literal")) : null;
        if (locator.EliPath is not null && eli is null) throw DifferentIdentity();

        var rawUri = Field(row, "item", "uri");
        if (!Uri.TryCreate(rawUri, UriKind.Absolute, out var item) ||
            item.Scheme is not ("http" or "https") || !item.IsDefaultPort ||
            item.Host != OfficialBudgetHosts.Publications || item.UserInfo.Length > 0 ||
            item.Query.Length > 0 || item.Fragment.Length > 0 || !ItemPathPattern().IsMatch(item.AbsolutePath))
            throw Changed();

        // The repository publishes legacy HTTP identity URIs. Fetch their official HTTPS representation only.
        return new(new Uri("https://" + OfficialBudgetHosts.Publications + item.AbsolutePath), title, date, eli);
    }

    private static string? CheckedEli(Locator locator, string raw)
    {
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.Host != EliHost || !uri.IsDefaultPort || uri.UserInfo.Length > 0 ||
            uri.Query.Length > 0 || uri.Fragment.Length > 0 || !uri.AbsolutePath.StartsWith("/eli/", StringComparison.Ordinal))
            throw Changed();

        var path = uri.AbsolutePath["/eli/".Length..];
        if (!EliPattern().IsMatch(path))
            return locator.EliPath is null ? null : throw DifferentIdentity();
        if (ParseQuery(path).Celex != locator.Celex || locator.EliPath is { } expected && path != expected)
            throw DifferentIdentity();
        return "https://" + EliHost + uri.AbsolutePath;
    }

    private static string Field(JsonElement row, string name, string type)
    {
        var field = row.GetProperty(name);
        return field.GetProperty("type").GetString() == type
            ? field.GetProperty("value").GetString() ?? throw Changed()
            : throw Changed();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    internal static SearchDocument ReadText(
        Locator locator, Publication item, byte[] bytes, DateTimeOffset retrieved, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var document = new HtmlParser().ParseDocument(new MemoryStream(bytes, writable: false));
        var head = document.DocumentElement;
        var body = document.Body;
        if (head?.GetAttribute("xmlns") != "http://www.w3.org/1999/xhtml" || body is null ||
            body.QuerySelector("p") is null || body.QuerySelector("script, iframe, form") is not null)
            throw Changed();

        if (locator.Version is { } version)
        {
            var reference = body.QuerySelector(".reference")?.TextContent;
            var expectedDate = DateOnly.ParseExact(version, "yyyy-MM-dd", CultureInfo.InvariantCulture)
                .ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            if (reference is null || !reference.Contains(locator.Celex[..10], StringComparison.Ordinal) ||
                !reference.Contains(expectedDate, StringComparison.Ordinal) ||
                !reference.Contains("— " + locator.LanguageDisplay + " —", StringComparison.Ordinal))
                throw DifferentIdentity();
        }

        var paragraphs = body.QuerySelectorAll("p, h1, h2, h3, h4")
            .Select(element => Whitespace().Replace(element.TextContent.Trim(), " ")).Where(value => value.Length > 0);
        var excerpt = new System.Text.StringBuilder();
        var truncated = false;
        foreach (var paragraph in paragraphs)
        {
            cancellation.ThrowIfCancellationRequested();
            var available = MaximumTextLength - excerpt.Length;
            if (paragraph.Length + 2 > available)
            {
                var characters = available - 2;
                if (characters > 0)
                {
                    if (char.IsHighSurrogate(paragraph[characters - 1])) characters--;
                    excerpt.Append(paragraph, 0, characters);
                }
                truncated = true;
                break;
            }
            excerpt.Append(paragraph).Append('\n').Append('\n');
        }
        if (excerpt.Length < 20) throw Changed();

        var details = new Dictionary<string, string>
        {
            ["documentKind"] = "eu-legislation",
            ["language"] = locator.Language,
            ["edition"] = locator.Version is null ? "official-journal-publication" : "dated-consolidation",
            ["documentDate"] = item.Date,
            ["textScope"] = truncated ? "bounded-excerpt" : "extracted-text",
            ["textFormat"] = MediaType,
            ["proof"] = "cellar-wemi-xhtml-item",
            ["reuse"] = Reuse
        };
        if (locator.Version is { } editionDate) details["editionDate"] = editionDate;
        if (item.Eli is { } eli) details["eli"] = eli;
        return new(LegislationSource + ":" + locator.Celex + ":" + locator.Language,
            LegislationSource, item.Title, item.Item.AbsoluteUri, Publisher, "", locator.Celex,
            item.Date, retrieved, Convert.ToHexStringLower(SHA256.HashData(bytes)),
            excerpt.ToString().TrimEnd(), "verified-extraction")
        {
            Details = details,
            NextAction = locator.Version is null
                ? InstitutionResearchHandoffs.EuTextCitation(locator.Celex, locator.Language, item.Date)
                : null
        };
    }
}
