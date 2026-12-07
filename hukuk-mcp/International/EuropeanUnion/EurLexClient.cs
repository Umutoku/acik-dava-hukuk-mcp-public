using System.Text.Json;
using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;
using static AcikDava.HukukMcp.CellarAddresses;

namespace AcikDava.HukukMcp;

internal static class EurLexClient
{
    const string CelexPattern = @"3[0-9]{4}[RLD][0-9]{4}";
    const string EliPattern = @"(?:reg|dir|dec)/[12][0-9]{3}/[1-9][0-9]{0,5}/oj";

    static bool IsCelex(string value) => Regex.IsMatch(value, @"\A" + CelexPattern + @"\z");
    static bool IsEli(string value) => Regex.IsMatch(value, @"\A" + EliPattern + @"\z");
    internal static bool IsEurLexId(string value) => IsCelex(value) || IsEli(value);

    internal static string EurLexUrl(string id)
    {
        var alias = CellarResource + (IsCelex(id) ? "celex/" : "eli/") + id;
        var query = $$"""
            PREFIX owl: <http://www.w3.org/2002/07/owl#>
            PREFIX cdm: <http://publications.europa.eu/ontology/cdm#>
            SELECT DISTINCT ?celex ?eli ?date ?title WHERE {
              ?work owl:sameAs <{{alias}}> ; owl:sameAs ?celex ; cdm:work_date_document ?date .
              FILTER(STRSTARTS(STR(?celex), "{{CellarResource}}celex/"))
              OPTIONAL { ?work cdm:resource_legal_eli ?eli }
              ?expression cdm:expression_belongs_to_work ?work ;
                cdm:expression_uses_language <{{CellarResource}}authority/language/ENG> ;
                cdm:expression_title ?title .
            } LIMIT 2
            """;
        return CellarEndpoint + "?query=" + Uri.EscapeDataString(query) +
            "&format=application%2Fsparql-results%2Bjson";
    }

    internal static bool EurLexRequest(Uri uri)
    {
        if (uri.AbsolutePath != "/webapi/rdf/sparql" || uri.Query.Length > 1500) return false;
        var match = Regex.Match(Uri.UnescapeDataString(uri.Query),
            @"owl:sameAs <http://publications\.europa\.eu/resource/(?:celex|eli)/(" + CelexPattern + "|" + EliPattern + ")>");
        return match.Success && uri.AbsoluteUri == EurLexUrl(match.Groups[1].Value);
    }

    public static OfficialPublicDocument Read(byte[] bytes, string id)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 12 });
            var rows = json.RootElement.GetProperty("results").GetProperty("bindings");
            if (rows.GetArrayLength() == 0)
                throw new ResearchFailure("not-found", "EUR-Lex kaydı bulunamadı.");
            if (rows.GetArrayLength() != 1) throw Unrecognized();
            var row = rows[0];
            string Field(string name, string type)
            {
                var entry = row.GetProperty(name);
                return entry.GetProperty("type").GetString() == type
                    ? entry.GetProperty("value").GetString() ?? throw Unrecognized()
                    : throw Unrecognized();
            }
            var celexAlias = Field("celex", "uri");
            if (!celexAlias.StartsWith(CellarResource + "celex/", StringComparison.Ordinal)) throw Unrecognized();
            var celex = celexAlias[(CellarResource.Length + "celex/".Length)..];
            if (!IsCelex(celex)) throw Unrecognized();

            string? eli = null;
            if (row.TryGetProperty("eli", out _))
            {
                var eliAlias = Field("eli", "literal");
                var match = Regex.Match(eliAlias, @"\Ahttps?://data\.europa\.eu/eli/(" + EliPattern + @")\z");
                if (!match.Success) throw Unrecognized();
                eli = match.Groups[1].Value;
            }
            if (IsCelex(id) ? celex != id : !IsEli(id) || eli != id) throw Unrecognized();
            var title = Field("title", "literal").Trim();
            if (title.Length is <1 or >1024 || title.Any(char.IsControl)) throw Unrecognized();

            return new(title, "eu-legislation", celex, Date(Field("date", "literal"), ["yyyy-MM-dd"]),
                "ENG", "cellar-metadata-only", "", "https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX:" + celex,
                Eli: eli is null ? null : "https://eur-lex.europa.eu/eli/" + eli);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Unrecognized();
        }
    }
}
