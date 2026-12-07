using System.Globalization;
using System.Security.Cryptography;

namespace AcikDava.HukukMcp;

internal sealed class TradeRemedySearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new TradeRemedySearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "trade-remedy";
    internal const string Safeguard = "trade-safeguard";
    private const int PageSize = 20;
    private const int IndexLimit = 2 * 1024 * 1024;
    private const int DocumentLimit = 6 * 1024 * 1024;
    private const string Partial = "partial";

    internal static bool Supports(string source) => source is Source or Safeguard;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        var selection = TradeRemedySelection.Parse(query) ?? throw new ResearchFailure(
            "invalid-query", ResearchMessages.Get(ResearchMessages.TradeRemedyQuery));
        if (filters with { From = null, To = null } != new SearchFilters() ||
            (source == Safeguard || selection.Phase == TradeRemedyPhase.Completed) &&
                (filters.From is not null || filters.To is not null))
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.TradeRemedyFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        var selection = TradeRemedySelection.Parse(input.Query)!;
        var safeguard = input.Source == Safeguard;
        var readWorkbook = !safeguard && selection.Phase != TradeRemedyPhase.Completed;
        var index = TradeRemedyDirectory.Index(safeguard, readWorkbook ? TradeRemedyPhase.Investigation : selection.Phase,
            readWorkbook ? 1 : input.Page);
        using var request = new HttpRequestMessage(HttpMethod.Get, index);
        var bytes = await transport.Fetch(request, IndexLimit, TradeRemedyDirectory.Html, cancellation, authorize);
        if (readWorkbook)
            return await SearchWorkbook(input, selection, index, bytes, cancellation);
        var directory = TradeRemedyDirectory.Read(index, bytes, safeguard);
        var matches = directory.Cases.Where(row => selection.Matches(row, input.Filters)).ToArray();
        if (selection.Number is not null && matches is [var exact])
        {
            using var detail = new HttpRequestMessage(HttpMethod.Get, exact.Address);
            var content = await transport.FetchFollowing(index, detail, IndexLimit, TradeRemedyDirectory.Html, cancellation);
            var notices = TradeRemedyDirectory.ReadNotices(exact, content);
            var selected = ChooseNotice(selection.Phase, notices, exact.Number);
            return await Exact(input.Source, selection.Phase, exact with { Notice = selected }, exact.Address,
                index, notices, cancellation);
        }
        return new(matches.Select(row => Record(input.Source, selection.Phase, row, index)).ToArray(),
            matches.Length, PageSize, SearchScope: "official-trade-remedy-directory", TotalKnown: !directory.HasMore && input.Page == 1,
            HasMore: directory.HasMore, IncompleteReason: directory.HasMore ? Message(ResearchMessages.TradeRemedyScope) : null);
    }

    private async Task<SearchPage> SearchWorkbook(SearchRequest input, TradeRemedySelection selection, Uri index,
        byte[] html, CancellationToken cancellation)
    {
        var address = TradeRemedyDirectory.ReadWorkbookAddress(index, html, selection.Phase);
        using var download = new HttpRequestMessage(HttpMethod.Get, address);
        var bytes = await transport.FetchFollowing(index, download, IndexLimit, TradeRemedyWorkbook.Media, cancellation);
        var matches = TradeRemedyWorkbook.Read(address, bytes, selection.Phase)
            .Where(row => selection.Matches(row, input.Filters)).ToArray();
        var page = matches.Skip((input.Page - 1) * PageSize).Take(PageSize).ToArray();
        if (selection.Number is not null && page is [var exact] && matches.Length == 1)
            return await Exact(input.Source, selection.Phase, exact, address, index, exact.Notice is { } notice ? [notice] : [], cancellation);
        var scope = "official-trade-remedy-workbook";
        return new(page.Select(row => Record(input.Source, selection.Phase, row, index)).ToArray(),
            matches.Length, PageSize, SearchScope: scope, HasMore: input.Page * PageSize < matches.Length);
    }

    private async Task<SearchPage> Exact(string source, TradeRemedyPhase phase, TradeRemedyCase item, Uri previous,
        Uri index, TradeRemedyNotice[] notices, CancellationToken cancellation)
    {
        TradeRemedyGazetteProof? proof = null;
        if (item.Notice is { } gazette)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, gazette.Address);
            var media = gazette.Address.AbsolutePath.EndsWith(".pdf", StringComparison.Ordinal) ? TradeRemedyDirectory.Pdf : TradeRemedyDirectory.Html;
            try
            {
                var bytes = await transport.FetchFollowing(previous, request, DocumentLimit, media, cancellation);
                proof = TradeRemedyGazette.Verify(gazette, bytes, item.Product, cancellation);
            }
            catch (ResearchFailure failure) when (failure.Code is "identity-unverified" or "unavailable" or "not-found" or
                "timeout" or "source-changed" or "redirect" or "too-large") { }
            catch (Exception failure) when (failure is InvalidDataException or ArgumentException or FormatException) { }
        }
        return new([Record(source, phase, item, index, proof, notices)], 1, PageSize, SearchScope: "official-trade-remedy-evidence",
            HasMore: false, IncompleteReason: proof is null ? Message(ResearchMessages.TradeRemedyEvidence) : null);
    }

    private SearchDocument Record(string source, TradeRemedyPhase phase, TradeRemedyCase item, Uri index,
        TradeRemedyGazetteProof? proof = null, TradeRemedyNotice[]? notices = null)
    {
        var details = new Dictionary<string, string>
        {
            ["documentType"] = phase == TradeRemedyPhase.Measure ? "trade-measure" : "trade-investigation",
            ["phase"] = phase switch { TradeRemedyPhase.Measure => "in-force-list", TradeRemedyPhase.Completed => "completed", _ => "ongoing" },
            ["instrument"] = item.Instrument,
            ["product"] = item.Product,
            ["countries"] = item.Countries,
            ["indexUrl"] = index.AbsoluteUri,
            ["sourceUrl"] = item.Address.AbsoluteUri
        };
        Set(details, "fileNumber", item.Docket);
        Set(details, "tariffCode", item.TariffCode);
        Set(details, "measureType", item.MeasureType);
        Set(details, "ministryListedGazetteIssue", item.ListedIssue ?? item.Notice?.ListedIssue);
        Set(details, "ministryListedGazetteDate", item.ListedDay?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var date = item.ListedDay?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
        if (item.Notice is { } notice)
        {
            details["gazetteNoticeNumber"] = notice.Number;
            details["gazetteDocumentType"] = notice.Kind;
            details["gazetteUrl"] = notice.Address.AbsoluteUri;
            details["gazetteProof"] = proof is null ? "ministry-link-only" : "official-document-verified";
            if (proof is not null)
            {
                date = notice.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                details["gazettePublishedOn"] = date;
                details["gazetteIssue"] = proof.Issue;
                details["gazetteSubjectProof"] = proof.SubjectProof;
            }
        }
        if (notices is { Length: > 1 })
            details["relatedGazetteLinks"] = string.Join('\n', notices.Select(notice =>
                $"{notice.Kind} {notice.Number} {notice.Address.AbsoluteUri}"));
        var key = Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
            $"{item.Docket} {item.Product} {item.Countries} {item.Instrument} {item.MeasureType} {item.Address.AbsolutePath}")))[..18];
        return new SearchDocument($"{source}:{phase}:{item.Number}:{key}", source, item.Title, item.Address.AbsoluteUri,
            "", item.Docket ?? "", item.Number, date, clock.GetUtcNow(), proof?.Sha256 ?? "",
            State: notices is not null && proof is null ? Partial : "metadata") { Details = details };
    }

    private static TradeRemedyNotice? ChooseNotice(TradeRemedyPhase phase, TradeRemedyNotice[] notices, string caseNumber) =>
        phase switch
        {
            TradeRemedyPhase.Measure => notices.FirstOrDefault(notice => notice.Kind is "measure-decision" or "measure-notice")
                ?? notices.FirstOrDefault(notice => notice.Kind == "closing-notice"),
            TradeRemedyPhase.Completed => notices.FirstOrDefault(notice => notice.Kind == "closing-notice"),
            _ => notices.FirstOrDefault(notice => notice.Kind == "opening-notice" && notice.Number == caseNumber)
        };

    private static void Set(Dictionary<string, string> details, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            details[name] = value;
    }

    internal static ResearchFailure Changed() => new("source-changed", Message(ResearchMessages.TradeRemedyResponse));
    internal static ResearchFailure Unverified() => new("identity-unverified", Message(ResearchMessages.TradeRemedyEvidence));
    private static string Message(string key) => ResearchMessages.Get(key);
}

internal sealed record TradeRemedySelection(TradeRemedyPhase Phase, string Term, string? Country, string? Number)
{
    internal static TradeRemedySelection? Parse(string query)
    {
        var parts = query.Split(':', 2, StringSplitOptions.TrimEntries);
        var label = parts.Length == 2 ? SearchText.FoldTurkish(parts[0]) : "";
        var phase = label switch
        {
            "" or "sorusturma" => TradeRemedyPhase.Investigation,
            "onlem" => TradeRemedyPhase.Measure,
            "tamamlanan" => TradeRemedyPhase.Completed,
            _ => (TradeRemedyPhase?)null
        };
        var terms = parts[^1].Split('|', StringSplitOptions.TrimEntries);
        if (phase is null || terms.Length is < 1 or > 2 ||
            terms.Any(term => term != "*" && (term.Length is < 2 or > 120 || !term.Any(char.IsLetterOrDigit))) ||
            terms.Length == 2 && terms[1] == "*")
            return null;
        var match = TradeRemedyDirectory.NoticeNumber().Match(terms[0]);
        var number = match.Success && match.Length == terms[0].Length ? match.Value : null;
        return new(phase.Value, terms[0], terms.Length == 2 ? terms[1] : null, number);
    }

    internal bool Matches(TradeRemedyCase row, SearchFilters filters)
    {
        if (Number is not null ? Number != row.Number :
            Term != "*" && !Contains(row.Product, Term) && !Contains(row.Title, Term))
            return false;
        if (Country is not null && !Contains(row.Countries, Country))
            return false;
        if (SearchRequest.TryDate(filters.From, out var from) && !(row.ListedDay >= from))
            return false;
        return !SearchRequest.TryDate(filters.To, out var to) || row.ListedDay <= to;
    }

    private static bool Contains(string field, string term) =>
        SearchText.FoldTurkish(field).Contains(SearchText.FoldTurkish(term), StringComparison.Ordinal);
}
