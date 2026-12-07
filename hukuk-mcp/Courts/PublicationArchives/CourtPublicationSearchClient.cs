using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class CourtPublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new CourtPublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Danistay = "danistay-bulletin";
    internal const string Aym = "aym-norm-notice";
    internal const string NoticePath = "/tr/haberler/norm-denetimi-basin-duyurulari/";
    internal const string SampleDocket = "2025/156";
    internal const string SampleSlug = "sure-sinirlamasi-olmaksizin-yoksulluk-nafakasina-hukmedilmesine-imkan-taniyan-kurala-iliskin-itiraz-basvurusu-hakkinda-karar";
    private const string BulletinPath = "/assets/images/yayinlar/dergi/";
    private const int HtmlLimit = 1024 * 1024;
    private const int PdfLimit = 24 * 1024 * 1024;

    private static readonly IReadOnlyDictionary<string, CourtBulletinLocator> Bulletins =
        new Dictionary<string, CourtBulletinLocator>(StringComparer.Ordinal)
        {
            ["2025-10/11"] = new("2025-10-10-10-48-6102417.pdf", "11", "2025-10",
                "Doğal gaz, elektrik, LPG ve petrol piyasası karar bülteni",
                "PETROL PİYASASI İŞLERİ HAKKINDA"),
            ["1965-2024"] = new("2025-10-09-02-08-8628769.pdf", "2", "2021-02",
                "İçtihatları Birleştirme Kurulu karar bülteni",
                "İÇTİHATLARI BİRLEŞTİRME KURULU", "1965", "2024", "2025-10-09")
        };

    internal static bool Supports(string? source) => source is Danistay or Aym;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.CourtPublicationFilters));
        if (source == Danistay ? !Bulletins.ContainsKey(query) : query != SampleDocket && !NoticeSlug().IsMatch(query))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.CourtPublicationQuery));
    }

    internal Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        return request.Source == Danistay
            ? Bulletin(request.Query, authorize, cancellation)
            : Notice(request.Query, authorize, cancellation);
    }

    private async Task<SearchPage> Bulletin(string query, Action authorize, CancellationToken token)
    {
        var locator = Bulletins[query];
        using var get = new HttpRequestMessage(HttpMethod.Get,
            "https://" + OfficialBudgetHosts.DanistayPublications + BulletinPath + locator.File);
        get.Headers.Accept.ParseAdd("application/pdf");
        var bytes = await transport.Fetch(get, PdfLimit, "application/pdf", token, authorize);
        var evidence = CourtPublicationEvidence.ReadBulletin(bytes, locator, token);
        var details = evidence.Metadata;
        var result = new SearchDocument($"{Danistay}:{query}", Danistay, locator.Title, get.RequestUri!.AbsoluteUri,
            "Danıştay", "", "", "", clock.GetUtcNow(), Hash(bytes)) { Details = details };
        return One(result, details["documentKind"]);
    }

    private async Task<SearchPage> Notice(string query, Action authorize, CancellationToken token)
    {
        var slug = query == SampleDocket ? SampleSlug : query;
        using var get = new HttpRequestMessage(HttpMethod.Get,
            "https://" + OfficialBudgetHosts.AymNotices + NoticePath + slug + "/");
        get.Headers.Accept.ParseAdd("text/html");
        var bytes = await transport.Fetch(get, HtmlLimit, "text/html", token, authorize);
        var notice = CourtPublicationEvidence.ReadNotice(bytes);
        if (query == SampleDocket && notice.Docket != SampleDocket)
            throw CourtPublicationEvidence.Changed();

        var details = new Dictionary<string, string>
        {
            ["documentKind"] = "aym-norm-press-notice",
            ["proof"] = "official-press-notice",
            ["publicationDate"] = notice.PublishedOn,
            ["noticeNumber"] = notice.Number,
            ["legalScope"] = "press-notice"
        };
        var decisionNumber = "";
        string? incomplete = null;
        if (notice.DecisionId is { } id)
        {
            try
            {
                using var post = new HttpRequestMessage(HttpMethod.Post, CourtPortalSearchClient.AymEndpoint) {
                    Content = JsonContent.Create(new { id, kararTipi = CourtDecisionSources.NormKind, size = 1 })
                };
                var row = await transport.FetchFollowing(get.RequestUri!, post, 5 * 1024 * 1024, "application/json", token);
                decisionNumber = CourtPublicationEvidence.VerifyDecision(row, id, notice);
                details["fullDecisionUrl"] = AymDecisionReader.Link(CourtDecisionSources.NormKind, id);
                details["fullDecisionEvidence"] = "official-decision-identity-matched";
            }
            catch (ResearchFailure error)
            {
                details["fullDecisionEvidence"] = "unverified";
                details["fullDecisionError"] = error.Code;
                incomplete = ResearchMessages.Get(ResearchMessages.CourtPublicationScope);
            }
        }
        var record = new SearchDocument($"{Aym}:{slug}", Aym, notice.Title, get.RequestUri!.AbsoluteUri,
            CourtDecisionSources.ConstitutionalCourt, notice.Docket, decisionNumber, notice.DecisionDate,
            clock.GetUtcNow(), Hash(bytes)) { Details = details };
        return One(record, details["documentKind"], incomplete);
    }

    private static SearchPage One(SearchDocument document, string kind, string? incomplete = null) =>
        new([document], 1, 1, SearchScope: kind, HasMore: false, IncompleteReason: incomplete);

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+){1,32}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NoticeSlug();
}
