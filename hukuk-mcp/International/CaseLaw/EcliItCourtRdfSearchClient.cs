using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class EcliItCourtRdfSearchClient(OfficialTransport transport, TimeProvider clock)
{
    private const string Source = EcliItGazetteSearchClient.Source;
    private const string Scope = "italian-constitutional-court-rdf-metadata";
    private const string Court = "Corte costituzionale";
    private const string MediaType = "application/sparql-results+json";
    private const string Origin = "https://" + OfficialBudgetHosts.ItalianCourtOpenData;
    private const string Resolver = "https://e-justice.europa.eu";
    private const string Ontology = Origin + "/ontology/";
    private const int MaximumBytes = 32 * 1024;

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        EcliItGazetteSearchClient.Validate(request.Source, request.Query, request.Page, request.Filters);
        var identity = ItalianEcliIdentity.Parse(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, Address(identity));
        message.Headers.Accept.ParseAdd(MediaType);
        var bytes = await transport.Fetch(message, MaximumBytes, MediaType, cancellation, authorize);
        var result = Parse(bytes, identity, clock.GetUtcNow());
        return new(result is null ? [] : [result], result is null ? 0 : 1, 1, SearchScope: Scope, HasMore: false);
    }

    internal static Uri Address(ItalianEcliIdentity identity)
    {
        var subject = Subject(identity);
        var query = $$"""
            SELECT ?identifier ?number ?year ?kind ?label WHERE {
                <{{subject}}> <http://purl.org/dc/elements/1.1/identifier> ?identifier ;
                    <http://dbpedia.org/ontology/number> ?number ;
                    <http://www.w3.org/2006/time#year> ?year ;
                    <http://purl.org/dc/elements/1.1/type> ?kind ;
                    <http://www.w3.org/2000/01/rdf-schema#label> ?label .
            } LIMIT 2
            """;
        return new(Origin + "/sparql/endpoint?query=" + Uri.EscapeDataString(query));
    }

    internal static SearchDocument? Parse(byte[] bytes, ItalianEcliIdentity identity, DateTimeOffset observedAt)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            var head = Property(Property(root, "head"), "vars");
            if (head.ValueKind != JsonValueKind.Array || head.GetArrayLength() != 5 ||
                !head.EnumerateArray().Select(String).SequenceEqual(["identifier", "number", "year", "kind", "label"]))
                throw Changed();

            var rows = Property(Property(root, "results"), "bindings");
            if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > 1)
                throw Changed();
            if (rows.GetArrayLength() == 0)
                return null;

            var row = rows[0];
            var identifier = Binding(row, "identifier", "uri");
            var kind = Binding(row, "kind", "uri") switch
            {
                Ontology + "TipoPronuncia/Sentenza" => "Sentenza",
                Ontology + "TipoPronuncia/Ordinanza" => "Ordinanza",
                _ => throw Changed()
            };
            var judgment = FormattableString.Invariant($"{identity.Number}/{identity.Year:D4}");
            var label = Binding(row, "label", "literal");
            if (!IsExactEcliLink(identifier, identity) ||
                Binding(row, "number", "literal") != identity.Number.ToString(CultureInfo.InvariantCulture) ||
                Binding(row, "year", "literal") != identity.Year.ToString(CultureInfo.InvariantCulture) ||
                label != $"{kind} {judgment}")
                throw Changed();

            var details = new Dictionary<string, string>
            {
                ["proof"] = "official-italy-constitutional-court-rdf",
                ["ecli"] = identity.Value,
                ["country"] = "IT",
                ["courtCode"] = "COST",
                ["judgmentNumber"] = judgment,
                ["documentType"] = kind,
                ["ecliResolverUrl"] = identifier,
                ["language"] = "it",
                ["publicationStatus"] = "metadata-only"
            };
            var url = Origin + "/sparql/snorql/?describe=" + Uri.EscapeDataString(Subject(identity));
            return new($"{Source}:rdf:{identity.Value}", Source, $"{Court} · {label}", url, Court, "",
                identity.Value, "", observedAt, Convert.ToHexStringLower(SHA256.HashData(bytes))) { Details = details };
        }
        catch (JsonException)
        {
            throw Changed();
        }
    }

    private static bool IsExactEcliLink(string value, ItalianEcliIdentity identity)
    {
        if (!value.StartsWith(Resolver + "/ecli/IT001/lang/", StringComparison.Ordinal))
            return false;
        var segments = value[(Resolver.Length + "/ecli/IT001/lang/".Length)..].Split('/');
        return segments is [var version, var leaf] && Version().IsMatch(version) && leaf == identity.Value + ".html";
    }

    private static string Subject(ItalianEcliIdentity identity) =>
        FormattableString.Invariant($"{Ontology}Pronuncia/{identity.Number}/{identity.Year:D4}");

    private static string Binding(JsonElement row, string key, string type)
    {
        var value = Property(row, key);
        return String(Property(value, "type")) == type && String(Property(value, "value")) is { Length: > 0 and <= 512 } text
            ? text : throw Changed();
    }

    private static JsonElement Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : throw Changed();

    private static string String(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? element.GetString()! : throw Changed();

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.EcliItCourtRdfResponse));

    [GeneratedRegex(@"\A[0-9]{8,20}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Version();
}
