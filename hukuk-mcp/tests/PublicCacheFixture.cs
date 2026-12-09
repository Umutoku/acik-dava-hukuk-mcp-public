using System.Net;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;
using ModelContextProtocol.Server;

internal static class PublicCacheFixture
{
    private const string CompetitionId = "67e8ddfb-79e7-4da9-9c54-52d51df65311";
    private const string ErrorSentinel = "SUPPRESSED-UPSTREAM-SENTINEL";

    internal static async Task Run(string directory, string budgetDirectory, string? fault = null)
    {
        var clock = new ManualClock { Now = DateTimeOffset.UtcNow };
        var cache = new PublicCacheStore(directory);
        using var http = new HttpClient(new StubHandler(request =>
        {
            if (request.RequestUri is { Host: OfficialBudgetHosts.Bedesten, AbsolutePath: UyapStatuteClient.TreePath })
            {
                if (request.Method != HttpMethod.Post)
                    throw new Exception("Unexpected fixture statute request method.");
                clock.Now += RequestBudget.MinimumInterval;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"SUPPRESSED-MALFORMED-STATUTE-SENTINEL", Encoding.UTF8, "application/json")
                };
            }
            if (request.RequestUri?.AbsolutePath == SayistayAuditSearchClient.CentralPath)
            {
                clock.Now += RequestBudget.MinimumInterval;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<html><body>SUPPRESSED-AUDIT-FORM-SENTINEL</body></html>", Encoding.UTF8, "text/html")
                };
            }
            if (request.RequestUri?.AbsolutePath == "/api/core/public/search")
            {
                clock.Now += RequestBudget.MinimumInterval;
                return Fault(fault);
            }
            if (request.RequestUri?.IdnHost == "www.rekabet.gov.tr")
            {
                clock.Now += RequestBudget.MinimumInterval;
                if (fault == "agency")
                    return Fault(null);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("%PDF-not-a-document " + ErrorSentinel, Encoding.UTF8, "application/pdf")
                };
            }
            if (fault == "publication-sources" && PublicationFailure(request.RequestUri?.IdnHost) is { } publicationFailure)
            {
                clock.Now += RequestBudget.MinimumInterval;
                return publicationFailure;
            }
            if (fault == "regulatory-publications")
            {
                if (request.RequestUri?.IdnHost == OfficialBudgetHosts.Sgk)
                {
                    clock.Now += RequestBudget.MinimumInterval;
                    throw new JsonException(ErrorSentinel);
                }
                if (request.RequestUri?.IdnHost == OfficialBudgetHosts.TspbPublic)
                {
                    clock.Now += RequestBudget.MinimumInterval;
                    return Fault("429");
                }
            }
            if (fault == "civic-and-trade" && CivicAndTradeFailure(request.RequestUri?.IdnHost) is { } civicFailure)
            {
                clock.Now += RequestBudget.MinimumInterval;
                return civicFailure;
            }
            if (fault == "european-publications" && EuropeanPublicationFailure(request.RequestUri?.IdnHost) is { } europeanFailure)
            {
                clock.Now += RequestBudget.MinimumInterval;
                return europeanFailure;
            }
            var data = request.RequestUri?.AbsolutePath switch
            {
                "/emsal-karar/searchDocuments" => """
                    {"data":{"total":2,"emsalKararList":[
                      {"documentId":"11","itemType":{"name":"YARGITAYKARARI"},"birimAdi":"3. Hukuk Dairesi",
                       "esasNo":"2020/123","kararNo":"2020/456","kararTarihiStr":"01.02.2020"},
                      {"documentId":"12","itemType":{"name":"YARGITAYKARARI"},"birimAdi":"9. Hukuk Dairesi",
                       "esasNo":"2021/123","kararNo":"2021/456","kararTarihiStr":"01.02.2021"}]}}
                    """,
                "/emsal-karar/getDocumentContent" => DecisionContent(request),
                _ => throw new Exception("Unexpected fixture destination.")
            };
            clock.Now += RequestBudget.MinimumInterval;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(data, Encoding.UTF8, "application/json") };
        }));
        var transport = new OfficialTransport(http, new RequestBudget(budgetDirectory, clock), clock);
        var search = new PublicSearch(new OfficialSearchClient(transport, clock),
            [new("yargitay", "sentetik", 1, new()), new("aym-norm", "sentetik hata", 1, new()),
                new("aym-norm", "sentetik toplu hata", 1, new()),
                new("competition-decisions", "24-27/653-272", 1, new()),
                new("tbb", "2026/832", 1, new()), new("rtuk", "2026/42/4", 1, new()),
                new("seddk", "1399", 1, new()),
                new("sgk", "2022/14", 1, new()), new("tspb", "genelge:58", 1, new()),
                new("sbb-yillik", "2027", 1, new()), new("trade-remedy", "sorusturma:2026/22", 1, new()),
                new("edpb-register", "18-5-5", 1, new()), new("hudoc-exec", "28749/18", 1, new()),
                new(OhchrJurisSearchClient.Source, "3761", 1, new()), new(EcliNlSearchClient.Source, "ECLI:NL:HR:2016:764", 1, new()),
                new(TreatyStatusSearchClient.HcchSource, "24 | TUR", 1, new()),
                new(InternationalDisputeSearchClient.WtoSource, "DS583", 1, new()),
                new(UyapStatuteClient.Source, "103273", 1, new(LawNumber: "6098", ArticleFrom: "49")),
                new(SayistayAuditSearchClient.Source, "Sentetik İdare", 1,
                    new(AuditCategory: SayistayAuditSearchClient.Central, AuditYear: 2025))], clock, cache);
        var reader = new PublicDecisionReader(new(transport, clock), search, ["bedesten:11", "bedesten:12"], cache);
        var institutions = new InstitutionReader(transport, clock, [new("competition", CompetitionId)], cache);
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        await using var server = McpServer.Create(new StreamServerTransport(input, output, AppInfo.PublicMcpName),
            PublicCatalogServer.CreateOptions(search, reader, institutions, null, new(cache, null, clock)));
        await server.RunAsync();
    }

    private static HttpResponseMessage? PublicationFailure(string? host) => host switch
    {
        OfficialBudgetHosts.Tbb => Fault(null),
        OfficialBudgetHosts.Rtuk => Fault("429"),
        OfficialBudgetHosts.Seddk => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>" + ErrorSentinel + "</body></html>", Encoding.UTF8, "text/html")
        },
        _ => null
    };

    private static HttpResponseMessage? CivicAndTradeFailure(string? host) => host switch
    {
        OfficialBudgetHosts.Sbb => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>" + ErrorSentinel + "</body></html>", Encoding.UTF8, "text/html")
        },
        BulletinSources.CommerceHost or BulletinSources.CommerceAlias => Fault("429"),
        _ => null
    };

    private static HttpResponseMessage? EuropeanPublicationFailure(string? host) => host switch
    {
        OfficialBudgetHosts.Edpb or OfficialBudgetHosts.OhchrJuris or OfficialBudgetHosts.Hcch => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>" + ErrorSentinel + "</body></html>", Encoding.UTF8, "text/html")
        },
        OfficialBudgetHosts.HudocExecution or OfficialBudgetHosts.RechtspraakData or OfficialBudgetHosts.Wto => Fault("429"),
        _ => null
    };

    private static HttpResponseMessage Fault(string? fault)
    {
        if (fault == "dns")
            throw new HttpRequestException(HttpRequestError.NameResolutionError, ErrorSentinel);
        if (fault == "tls")
            throw new HttpRequestException(ErrorSentinel, new AuthenticationException(ErrorSentinel));
        if (fault == "timeout")
            throw new OperationCanceledException(ErrorSentinel);
        var status = fault switch
        {
            "404" => HttpStatusCode.NotFound,
            "401" => HttpStatusCode.Unauthorized,
            "403" => HttpStatusCode.Forbidden,
            "429" => HttpStatusCode.TooManyRequests,
            null => HttpStatusCode.ServiceUnavailable,
            _ => throw new InvalidOperationException("Unexpected source fault fixture.")
        };
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(ErrorSentinel, Encoding.UTF8, "text/plain")
        };
        if (fault == "429")
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(3));
        return response;
    }

    private static string DecisionContent(HttpRequestMessage request)
    {
        using var payload = JsonDocument.Parse(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
        var id = payload.RootElement.GetProperty("data").GetProperty("documentId").GetString();
        var content = id switch
        {
            "11" => Convert.ToBase64String(Encoding.UTF8.GetBytes("<p>METIN-KALICI-OLMAMALI SENTETIK</p>")),
            "12" => "SUPPRESSED-MALFORMED-DECISION-SENTINEL!",
            _ => throw new Exception("Unexpected fixture decision.")
        };
        return JsonSerializer.Serialize(new { data = new { content, mimeType = "text/html", version = 2 } });
    }
}
