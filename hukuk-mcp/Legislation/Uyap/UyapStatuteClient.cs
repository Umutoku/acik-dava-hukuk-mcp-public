using System.Net.Http.Json;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class UyapStatuteClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        static source => source == Source,
        static (services, request, authorize, cancellation) =>
            new UyapStatuteClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        UyapStatuteRequest.Validate,
        ValidateSharedFilters: true,
        AcceptsLawNumber: true);

    internal const string Source = "uyap-mevzuat";
    internal const string Host = "mevzuat.adalet.gov.tr";
    internal const string DocumentPath = "/mevzuat/";
    internal const string Service = "https://" + OfficialBudgetHosts.Bedesten;
    internal const string TreePath = DocumentPath + "mevzuatMaddeTree";
    internal const string ContentPath = DocumentPath + "getDocumentContent";
    internal const string Application = "UyapMevzuat";
    internal const string DocumentType = "MEVZUAT";
    private const int IndexPageSize = 100;
    private const int TextPageSize = 20;
    private const string Json = "application/json";

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        var request = UyapStatuteRequest.From(input.Query, input.Filters);
        using var treeRequest = Post(TreePath, new { mevzuatId = request.DocumentId });
        var bytes = await transport.Fetch(treeRequest, 3 * 1024 * 1024, Json, token, authorize);
        var tree = UyapStatuteTree.Read(bytes, request, token);
        if (request.ArticleFrom is null && request.DocumentText is null)
        {
            var documents = Page(tree.Articles, input.Page, IndexPageSize)
                .Select(article => Result(request, tree, article)).ToArray();
            return new(documents, tree.Articles.Count, IndexPageSize, SearchScope: "uyap-statute-article-index");
        }

        var selection = UyapArticleSelection.SelectNodes(tree, request);
        using var contentRequest = Post(ContentPath, new { id = request.DocumentId, documentType = DocumentType });
        var payload = await transport.FetchFollowing(treeRequest.RequestUri!, contentRequest, 6 * 1024 * 1024, Json, token);
        var content = UyapStatuteText.Read(payload, request, token);
        var (fragments, incomplete) = UyapArticleSelection.SelectFragments(content, selection, request, token);
        var matches = Page(fragments, input.Page, TextPageSize)
            .Select(match => Result(request, tree, match.Node, content, match.Fragment)).ToArray();
        return new(matches, fragments.Count, TextPageSize, SearchScope: "uyap-statute-article-text", TotalKnown: !incomplete,
            IncompleteReason: incomplete ? ResearchMessages.Get(ResearchMessages.UyapStatuteIncompleteText) : null);
    }

    private static IEnumerable<T> Page<T>(IEnumerable<T> rows, int page, int pageSize) =>
        rows.Skip((page - 1) * pageSize).Take(pageSize);

    private SearchDocument Result(UyapStatuteRequest request, UyapStatuteTree tree, UyapArticleNode article,
        UyapStatuteText? content = null, UyapArticleFragment? fragment = null)
    {
        var sourceUrl = "https://" + Host + DocumentPath + request.DocumentId + "?query=" + request.LawNumber;
        var details = new Dictionary<string, string>
        {
            ["articleAddress"] = article.Address, ["articleId"] = article.Id,
            ["sectionPath"] = article.SectionPath.Length == 0 ? tree.Title : tree.Title + " / " + article.SectionPath,
            ["documentId"] = request.DocumentId, ["lawNumber"] = request.LawNumber, ["documentTitle"] = tree.Title
        };
        if (tree.PublishedUpdate is { } published)
            details["sourceUpdatedAt"] = published;
        if (article.PublishedUpdate is { } updated)
            details["articleSourceUpdatedAt"] = updated;
        if (content?.GazetteDate is { } gazetteDate)
        {
            details["gazettePublishedOn"] = gazetteDate;
            details["gazetteIssue"] = content.GazetteNumber!;
        }
        if (request.Paragraph is { } paragraph)
        {
            details["paragraph"] = paragraph.ToString(System.Globalization.CultureInfo.InvariantCulture);
            details["paragraphBasis"] = fragment!.ParagraphBasis!;
        }
        if (request.Clause is not null)
            details["clause"] = request.Clause;
        return new SearchDocument($"{Source}:{request.DocumentId}:{article.Id}", Source, article.Label, sourceUrl, "",
            request.LawNumber, "", "", clock.GetUtcNow(), content?.Sha256 ?? "", fragment?.Text ?? "",
            fragment is null ? "metadata" : fragment.Excerpt ? "excerpt" : "text", content?.Version ?? 0)
        {
            LegislationType = "kanun", Details = details
        };
    }

    internal static HttpRequestMessage Post<T>(string path, T data) => new(HttpMethod.Post, Service + path)
    {
        Content = JsonContent.Create(new { data, applicationName = Application })
    };

    internal static JsonElement OpenData(JsonDocument response)
    {
        var root = response.RootElement;
        if (root.GetProperty("metadata").GetProperty("FMTY").GetString() != "SUCCESS")
            throw Changed();
        return root.GetProperty("data");
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.UyapStatuteResponse));

    internal static ResearchFailure IdentityUnverified() =>
        new("identity-unverified", ResearchMessages.Get(ResearchMessages.UyapStatuteIdentity));

    internal static ResearchFailure UnverifiedBoundary() =>
        new("article-index-unverified", ResearchMessages.Get(ResearchMessages.UyapStatuteBoundary));
}
