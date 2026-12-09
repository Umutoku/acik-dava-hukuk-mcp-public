using System.Text.Json;
using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;
using static AcikDava.HukukMcp.CellarAddresses;

namespace AcikDava.HukukMcp;

internal static class InfoCuriaClient
{
    const string EcliPattern = @"ECLI:EU:[CTF]:[12][0-9]{3}:[1-9][0-9]{0,5}";
    internal const string SummaryKind = "eu-case-summary";
    const string EuCasePattern = @"[CTF]-[1-9][0-9]{0,4}/[0-9]{2}";
    const string EuDecisionCelex = @"6[0-9]{4}(?:CJ|CO|CC|TJ|TO|FJ|FO)[0-9]{4}(?:_RES|_SUM)?";

    internal static bool IsInfoCuriaId(string id) => Regex.IsMatch(id, @"\A(?:" + EcliPattern + "|" + EuCasePattern + @")\z");

    internal static IEnumerable<OfficialPublicDocument> VerifiableDocuments(string identifier, OfficialPublicDocument[] documents) =>
        documents.Any(item => item.Ecli == identifier && item.Kind != SummaryKind)
            ? documents.Where(item => item.Kind != SummaryKind)
            : documents;

    internal static string InfoCuriaUrl(string id)
    {
        var key = id.StartsWith("ECLI:", StringComparison.Ordinal) ? "ecli" : "ref";
        var query = $$"""
            PREFIX cdm: <http://publications.europa.eu/ontology/cdm#>
            SELECT DISTINCT ?ecli ?ref ?date ?title ?type ?celex WHERE {
              ?case cdm:dossier_identifier ?ref ; cdm:dossier_contains_work ?work .
              ?work cdm:case-law_ecli ?ecli ; cdm:work_date_document ?date ;
                cdm:resource_legal_type ?type ; cdm:resource_legal_id_celex ?celex .
              FILTER(STR(?{{key}})="{{id}}")
              FILTER(REGEX(STR(?celex),"^{{EuDecisionCelex}}$"))
              ?e cdm:expression_belongs_to_work ?work ;
                cdm:expression_uses_language <{{CellarResource}}authority/language/ENG> ;
                cdm:expression_title ?title .
            } ORDER BY DESC(?date) ?celex LIMIT 6
            """;
        return CellarEndpoint + "?query=" + Uri.EscapeDataString(query) + "&format=application%2Fsparql-results%2Bjson";
    }

    internal static bool InfoCuriaRequest(Uri uri)
    {
        if (uri.AbsolutePath != "/webapi/rdf/sparql" || uri.Query.Length > 1900) return false;
        var match = Regex.Match(Uri.UnescapeDataString(uri.Query), @"FILTER\(STR\(\?(?:ecli|ref)\)=""(" +
            EcliPattern + "|" + EuCasePattern + @")""\)");
        return match.Success && uri.AbsoluteUri == InfoCuriaUrl(match.Groups[1].Value);
    }

    public static OfficialPublicDocument[] Read(byte[] bytes, string id)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes,new JsonDocumentOptions { MaxDepth=12 });
            var rows = json.RootElement.GetProperty("results").GetProperty("bindings");
            if (rows.GetArrayLength() > 6) throw Unrecognized();
            var documents = new List<OfficialPublicDocument>();
            foreach (var row in rows.EnumerateArray())
            {
                string Field(string name)
                {
                    var entry = row.GetProperty(name);
                    return entry.GetProperty("type").GetString() == "literal" ?
                        entry.GetProperty("value").GetString() ?? throw Unrecognized() : throw Unrecognized();
                }
                var ecli = Field("ecli");
                var caseNumber = Field("ref");
                var celex = Field("celex");
                var type = Field("type");
                if (!Regex.IsMatch(ecli,@"\A"+EcliPattern+@"\z") ||
                    !Regex.IsMatch(caseNumber,@"\A"+EuCasePattern+@"\z") ||
                    !Regex.IsMatch(celex,@"\A"+EuDecisionCelex+@"\z") || celex.Substring(5,2) != type ||
                    ecli["ECLI:EU:".Length] != caseNumber[0] || id != ecli && id != caseNumber) throw Unrecognized();
                var kind = celex.Contains('_') ? SummaryKind : type[1] switch
                {
                    'J' => "eu-judgment",
                    'O' => "eu-order",
                    _ => "eu-opinion"
                };
                var title = SafeCourtTitle(Field("title").Split('#')[0]);
                var caseUrl = "https://infocuria.curia.europa.eu/tabs/jurisprudence?publishedId="+
                    Uri.EscapeDataString(caseNumber)+"&searchTerm="+Uri.EscapeDataString("\""+caseNumber+"\"")+"&sort=DOC_DATE-DESC";
                documents.Add(new(title,kind,caseNumber,Date(Field("date"),["yyyy-MM-dd"]),"ENG",
                    "cellar-english-metadata","", "https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX:"+celex,
                    Ecli:ecli,Celex:celex,CaseUrl:caseUrl));
            }
            return CourtMetadataResults(documents.DistinctBy(row=>row.SourceUrl).ToArray());
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Unrecognized();
        }
    }
}
