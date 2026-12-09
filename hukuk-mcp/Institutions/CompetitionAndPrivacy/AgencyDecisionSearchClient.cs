using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class AgencyDecisionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new AgencyDecisionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Competition = "competition-decisions";
    internal const string Kvkk = "kvkk-decisions";
    internal const string CompetitionQueryUrl = "https://www.rekabet.gov.tr/tr/Kararlar";
    internal const string KvkkQueryUrl = "https://www.kvkk.gov.tr/search-decision";
    private const int MaximumDirectoryBytes = 3 * 1024 * 1024;
    private const int MaximumEvidenceBytes = 8 * 1024 * 1024;
    private const string DecisionSummary = "decision-summary";
    private const string DecisionPdf = "decision-pdf";
    private static readonly Regex CompetitionNumber = new(
        @"\A[0-9]{2,4}-[0-9]{1,3}/[0-9]{1,7}-[0-9a-zA-Z]{1,10}(?:-[0-9a-zA-Z]{1,10})?\z", RegexOptions.NonBacktracking);
    private static readonly Regex KvkkNumber = new(@"\A[0-9]{4}/[0-9]{1,9}\z", RegexOptions.NonBacktracking);

    internal static bool Supports(string source) => source is Competition or Kvkk;
    internal static bool IsCompetitionNumber(string value) => CompetitionNumber.IsMatch(value);

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (filters with { From = null, To = null } != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.AgencyDecisionFilters));
        if (query.Length < 3 || !query.Any(char.IsLetterOrDigit))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.AgencyDecisionQuery));
        if (IsExact(source, query) && page != 1)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.AgencyDecisionQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        var competition = input.Source == Competition;
        var exact = IsExact(input.Source, input.Query);
        var directoryUrl = DirectoryUrl(input, exact);
        using var search = new HttpRequestMessage(HttpMethod.Get, directoryUrl);
        var html = await transport.Fetch(search, MaximumDirectoryBytes, "text/html", token, authorize);
        var directory = competition
            ? AgencyDecisionDirectory.ReadCompetition(html, directoryUrl)
            : AgencyDecisionDirectory.ReadKvkk(html, directoryUrl);
        var pageSize = Math.Max(1, directory.Entries.Count);
        if (directory.Entries.Count == 0 && directory.Total > 0 && (input.Page == 1 || directory.HasMore))
            throw Changed();

        if (!exact)
            return new(directory.Entries.Select(entry => Record(input.Source, entry)).ToArray(), directory.Total, pageSize,
                SearchScope: "official-agency-decision-search", TotalKnown: !directory.Incomplete, HasMore: directory.HasMore,
                IncompleteReason: directory.Incomplete ? ResearchMessages.Get(ResearchMessages.AgencyDecisionResponse) : null);

        var matching = directory.Entries.Where(entry => entry.Number.Equals(input.Query, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matching.Length > 1 || directory.Incomplete && matching.Length == 0 && directory.Total > 0)
            throw Changed();
        if (matching is not [var selected])
            return new([], 0, pageSize, SearchScope: "official-agency-decision-search",
                TotalKnown: !directory.HasMore, HasMore: false,
                IncompleteReason: directory.HasMore ? ResearchMessages.Get(ResearchMessages.AgencyDecisionResponse) : null);

        if (!InDateRange(selected, input.Filters))
            return new([Record(input.Source, selected)], 1, pageSize, SearchScope: "official-agency-decision-search", HasMore: false);

        using var document = new HttpRequestMessage(HttpMethod.Get, selected.Document);
        var bytes = await transport.FetchFollowing(directoryUrl, document, MaximumEvidenceBytes,
            competition ? "application/pdf" : "text/html", token);
        Verify(input.Source, selected, bytes, token);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        return new([Record(input.Source, selected, hash)], 1, pageSize,
            SearchScope: "official-agency-decision-document", HasMore: false);
    }

    internal static Uri DirectoryUrl(SearchRequest input, bool exact)
    {
        var query = Uri.EscapeDataString(input.Query);
        var page = input.Page.ToString(CultureInfo.InvariantCulture);
        return input.Source == Competition
            ? new($"{CompetitionQueryUrl}?{(exact ? "KararSayisi" : "PdfText")}={query}&page={page}")
            : new($"{KvkkQueryUrl}?parent=5406&q={query}&page={page}");
    }

    private static bool IsExact(string source, string query) => source == Competition
        ? IsCompetitionNumber(query) : KvkkNumber.IsMatch(query);

    private static bool InDateRange(AgencyDecisionEntry entry, SearchFilters filters)
    {
        _ = SearchRequest.TryDate(entry.Date, out var date);
        return (!SearchRequest.TryDate(filters.From, out var from) || date >= from) &&
            (!SearchRequest.TryDate(filters.To, out var to) || date <= to);
    }

    private static void Verify(string source, AgencyDecisionEntry selected, byte[] bytes, CancellationToken token)
    {
        try
        {
            var competition = source == Competition;
            var official = competition
                ? OfficialDecisionPdfReader.Read("competition", DocumentText.Pdf(bytes, token, addPageMarkers: true).Text)
                : KvkkDecisionReader.Read(bytes, selected.Document.AbsolutePath["/Icerik/".Length..],
                    html => DocumentText.Html(Encoding.UTF8.GetBytes(html), token));
            if (!official.Number.Equals(selected.Number, StringComparison.OrdinalIgnoreCase) ||
                official.Date != selected.Date || official.Coverage != (competition ? "decision-pdf-preview" : "summary"))
                throw Changed();
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    private SearchDocument Record(string source, AgencyDecisionEntry entry, string sha256 = "")
    {
        var competition = source == Competition;
        var kind = competition ? DecisionPdf : DecisionSummary;
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = kind,
            ["proof"] = sha256.Length == 0 ? "official-directory" : "official-source-verified"
        };
        if (entry.PublishedOn is { } publishedOn)
            details["publicationDate"] = publishedOn;
        if (entry.DecisionType is { } decisionType)
            details["decisionType"] = decisionType;
        return new($"{source}:{entry.Number}", source, entry.Title, entry.Document.AbsoluteUri,
            competition ? "Rekabet Kurulu" : "Kişisel Verileri Koruma Kurulu", "", entry.Number, entry.Date,
            clock.GetUtcNow(), sha256)
        {
            Details = details,
            NextAction = InstitutionResearchHandoffs.AgencyPreview(source, entry.Document,
                competition ? "decision-pdf-preview" : "summary")
        };
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.AgencyDecisionResponse));
}
