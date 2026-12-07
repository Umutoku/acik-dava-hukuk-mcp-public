using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class RightsDecisionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new RightsDecisionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Kdk = "kdk";
    internal const string Tihek = "tihek";
    internal const string Tbb = "tbb";
    internal const int PageSize = 10;
    private const int ListingLimit = 2 * 1024 * 1024;
    private const int DocumentLimit = 9 * 1024 * 1024;
    private const string TihekPdfPrefix = "pdf:";
    internal const string Html = "text/html";
    internal const string Pdf = "application/pdf";
    internal const string KdkPublisher = "Kamu Denetçiliği Kurumu";
    internal const string TihekPublisher = "Türkiye İnsan Hakları ve Eşitlik Kurumu";
    internal const string TbbPublisher = "Türkiye Barolar Birliği Disiplin Kurulu";

    internal static bool Supports(string source) => source is Kdk or Tihek or Tbb;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        var exact = Reference().IsMatch(query) || TihekDocumentLocator(source, query) is not null;
        if (filters with { From = null, To = null } != new SearchFilters() ||
            source == Tihek && !exact && (filters.From is not null || filters.To is not null))
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.RightsDecisionFilters));
        if (query.Length < 3 || !query.Any(char.IsLetterOrDigit) || exact && page != 1)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.RightsDecisionQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        if (TihekDocumentLocator(input.Source, input.Query) is { } selected)
            return await SearchTihekDocument(selected, input.Filters, authorize, token);

        var exact = Reference().IsMatch(input.Query);
        using var request = input.Source == Tbb
            ? RightsBarDecisions.Request(input, exact)
            : RightsDecisionTables.Request(input, exact);
        var bytes = await transport.Fetch(request, ListingLimit, input.Source == Tbb ? Html : "public-form-response",
            token, authorize, RightsDecisionDocument.RequiresVerification);
        var directory = input.Source == Tbb
            ? RightsBarDecisions.Read(bytes, request.RequestUri!)
            : RightsDecisionTables.Read(input.Source, bytes);
        var items = exact
            ? directory.Items.Where(row => row.LookupNumber == input.Query).ToArray()
            : directory.Items.ToArray();
        var more = directory.Total > input.Page * PageSize;
        if (!exact || items.Length != 1)
            return SearchMetadata(exact, directory, items, more);

        var item = items[0];
        if (!InDateRange(item.Date, input.Filters))
            return SearchMetadata(exact, directory, [], more);
        if (item.Document is not { } address)
            return SearchMetadata(exact, directory, items, more) with
            {
                IncompleteReason = ResearchMessages.Get(ResearchMessages.RightsDecisionPartial)
            };
        using var documentRequest = new HttpRequestMessage(HttpMethod.Get, address);
        var documentBytes = await transport.FetchFollowing(request.RequestUri!, documentRequest, DocumentLimit,
            input.Source == Tbb ? Html : Pdf, token, RightsDecisionDocument.RequiresVerification);
        var verified = RightsDecisionDocument.Verify(input.Source, item, documentBytes, token);
        return VerifiedPage(input.Source, input.Filters, item, verified);

        SearchPage SearchMetadata(bool exactLookup, RightsDecisionDirectory table, RightsDecisionRow[] rows, bool hasMore)
        {
            var complete = !table.Incomplete && (!exactLookup || !hasMore && rows.Length <= 1);
            return new(rows.Select(row => ToResult(input.Source, row)).ToArray(), exactLookup ? rows.Length : table.Total, PageSize,
                SearchScope: "official-rights-decision-directory", TotalKnown: complete, HasMore: !exactLookup && hasMore,
                IncompleteReason: complete ? null : ResearchMessages.Get(ResearchMessages.RightsDecisionPartial));
        }
    }

    private async Task<SearchPage> SearchTihekDocument(RightsDecisionRow selected, SearchFilters filters, Action authorize,
        CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, selected.Document);
        var bytes = await transport.Fetch(request, DocumentLimit, Pdf, token, authorize,
            RightsDecisionDocument.RequiresVerification);
        var verified = RightsDecisionDocument.Verify(Tihek, selected, bytes, token);
        return VerifiedPage(Tihek, filters, selected, verified);
    }

    private SearchPage VerifiedPage(string source, SearchFilters filters, RightsDecisionRow item, RightsDecisionProof proof)
    {
        var results = InDateRange(proof.Date, filters) ? new[] { ToResult(source, item, proof) } : [];
        return new(results, results.Length, PageSize, SearchScope: "official-rights-decision-document", HasMore: false);
    }

    private static RightsDecisionRow? TihekDocumentLocator(string source, string query)
    {
        if (source != Tihek || !query.StartsWith(TihekPdfPrefix, StringComparison.OrdinalIgnoreCase)) return null;
        if (query[TihekPdfPrefix.Length..].Split('|', StringSplitOptions.TrimEntries) is not [var number, var file] ||
            !Reference().IsMatch(number) || RightsDecisionTables.TihekPublishedPdf(file) is not { } address)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.RightsDecisionQuery));
        return new(number, number, "", null, "", $"{number} sayılı TİHEK kararı", address);
    }

    private SearchDocument ToResult(string source, RightsDecisionRow item, RightsDecisionProof? proof = null)
    {
        var (publisher, kind, index) = source switch
        {
            Kdk => (KdkPublisher, SearchText.FoldTurkish(item.DecisionType).Contains("tavsiye", StringComparison.Ordinal)
                ? "ombudsman-recommendation" : "ombudsman-decision", RightsDecisionTables.KdkIndex),
            Tihek => (TihekPublisher, "equality-decision", RightsDecisionTables.TihekIndex),
            _ => (TbbPublisher, "professional-discipline-decision", RightsBarDecisions.Index)
        };
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = kind,
            ["proof"] = proof is null ? "official-directory" : "official-document-verified",
            ["publishedFormat"] = source == Tbb ? Html : Pdf
        };
        if (item.DecisionType.Length > 0)
            details["decisionType"] = item.DecisionType;
        if (source == Kdk)
            details["applicationNumber"] = item.LookupNumber;
        var date = proof?.Date ?? item.Date;
        return new($"{source}:{item.LookupNumber}:{item.DecisionNumber}", source, item.Title,
            item.Document?.AbsoluteUri ?? index, publisher, item.BasisNumber, item.DecisionNumber,
            date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", clock.GetUtcNow(), proof?.Hash ?? "",
            proof?.Excerpt ?? "", proof is not null && proof.Excerpt.Length > 0 ? "excerpt" : "metadata") { Details = details };
    }

    private static bool InDateRange(DateOnly? date, SearchFilters filters) => date is null ||
        (!SearchRequest.TryDate(filters.From, out var from) || date >= from) &&
        (!SearchRequest.TryDate(filters.To, out var to) || date <= to);

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.RightsDecisionResponse));

    [GeneratedRegex(@"\A[0-9]{4}/[1-9][0-9]{0,9}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    internal static partial Regex Reference();
}

internal sealed record RightsDecisionRow(string LookupNumber, string DecisionNumber, string BasisNumber,
    DateOnly? Date, string DecisionType, string Title, Uri? Document);

internal sealed record RightsDecisionDirectory(RightsDecisionRow[] Items, int Total, bool Incomplete);

internal sealed record RightsDecisionProof(DateOnly Date, string Hash, string Excerpt);
