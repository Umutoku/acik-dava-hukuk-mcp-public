using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed record TitckPublication(string Code, string Title, string Kind, Uri Index, Uri Document,
    DateOnly EffectiveOn, string? ApprovalNumber = null, string? GazetteIssue = null, DateOnly? PublishedOn = null);

internal static class TitckPublicationCatalog
{
    internal const string Regulation = "regulation";
    internal const string Guidance = "guidance";
    internal const string GazetteSupplement = "1";
    internal const string CosmeticRegulationId = "40405";
    internal const string ClaimsGuideId = "KÜD-KLVZ-11";
    internal const string ClassificationGuideId = "KÜD-KLVZ-06";
    internal const string MbsRecord = "https://www.mevzuat.gov.tr/mevzuat?MevzuatNo=40405&MevzuatTur=7&MevzuatTertip=5";
    internal const string Portal = "https://" + OfficialBudgetHosts.Titck + "/mevzuat";
    private const string Origin = "https://" + OfficialBudgetHosts.Titck;
    internal static readonly Uri CosmeticIndex = new(Origin + "/faaliyetalanlari/kozmetik/kozmetik-mevzuati");
    internal static readonly Uri OctoberNotice = new(Origin + "/duyuru/kozmetik-firmalarinin-dikkatine-14102024155156");
    internal static readonly DateOnly OctoberNoticeDate = new(2024, 10, 14);
    internal static readonly IReadOnlyList<TitckPublication> Publications =
    [
        new(CosmeticRegulationId, "Kozmetik Ürünler Yönetmeliği", Regulation, CosmeticIndex,
            new("https://" + LegislativeSources.GazetteAlias + "/eskiler/2023/05/20230508M1-1.htm"),
            new(2023, 11, 8), GazetteIssue: "32184", PublishedOn: new(2023, 5, 8)),
        new(ClaimsGuideId, "Kozmetik Ürünlerin İddialarına İlişkin Kılavuz", Guidance, OctoberNotice,
            new(Origin + "/storage/Archive/2024/announcement/KozmetikrnddialarnalikinKlavuz_29cf4151-3bfd-4bb3-acf8-64dc8e2e3356.pdf"),
            new(2024, 10, 8), ApprovalNumber: "20490"),
        new(ClassificationGuideId, "Kozmetik Ürünler ile Sınır Teşkil Eden Ürünlere İlişkin Kılavuz", Guidance, OctoberNotice,
            new(Origin + "/storage/Archive/2024/announcement/KozmetikrnlerleSnrTekilEdenrnlereYnelikKlavuz_aefbdb85-3a8b-4487-bf86-8c1e6bf7dc84.pdf"),
            new(2024, 10, 11), ApprovalNumber: "20578")
    ];
}

internal sealed class TitckPublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new TitckPublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "titck";
    private const string Html = "text/html";
    private const int DirectoryLimit = 1024 * 1024;
    private const int DocumentLimit = 4 * 1024 * 1024;
    private const int PageSize = 10;
    private const string Scope = "official-titck-selected-publications";
    private const string DirectoryProof = "official-selected-catalogue";
    private const string DocumentProof = "official-document-verified";
    private const string ConflictProof = "official-revision-conflict";

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!TrySelect(query, out _))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.TitckPublicationQuery));
        if (page != 1 || filters with { From = null, To = null } != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.TitckPublicationFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var selector = TrySelect(request.Query, out var selected) ? selected : throw Changed();
        var matches = TitckPublicationCatalog.Publications.Where(selector)
            .Where(row => (!SearchRequest.TryDate(request.Filters.From, out var from) || row.EffectiveOn >= from) &&
                (!SearchRequest.TryDate(request.Filters.To, out var to) || row.EffectiveOn <= to)).ToArray();

        if (matches is not [var row])
        {
            return new(matches.Select(item => Record(item)).ToArray(), matches.Length, PageSize, SearchScope: Scope,
                TotalKnown: false, HasMore: false, IncompleteReason: ResearchMessages.Get(ResearchMessages.TitckPublicationScope));
        }

        using var listing = new HttpRequestMessage(HttpMethod.Get, row.Index);
        var indexBytes = await transport.Fetch(listing, DirectoryLimit, Html, cancellation, authorize);
        TitckPublicationEvidence.VerifyListing(row, indexBytes);
        using var document = new HttpRequestMessage(HttpMethod.Get, row.Document);
        var isRegulation = row.Kind == TitckPublicationCatalog.Regulation;
        var bytes = await transport.FetchFollowing(row.Index, document, DocumentLimit,
            isRegulation ? Html : RegulatorDecisionDocument.PdfMediaType, cancellation);
        var evidence = isRegulation
            ? TitckPublicationEvidence.ReadRegulation(row, bytes)
            : TitckPublicationEvidence.ReadGuidance(row, bytes, cancellation);
        return new([Record(row, evidence)], 1, PageSize, SearchScope: Scope, HasMore: false,
            IncompleteReason: evidence.RevisionConflict ? ResearchMessages.Get(ResearchMessages.TitckPublicationRevision) : null);
    }

    private SearchDocument Record(TitckPublication row, TitckPublicationEvidence? evidence = null)
    {
        var date = row.EffectiveOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = row.Kind,
            ["indexUrl"] = row.Index.AbsoluteUri,
            ["proof"] = evidence is null ? DirectoryProof : evidence.RevisionConflict ? ConflictProof : DocumentProof,
            ["effectiveOn"] = date
        };
        if (row.GazetteIssue is { } issue)
        {
            details["gazetteIssue"] = issue;
            details["gazettePublishedOn"] = row.PublishedOn!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            details["gazetteSupplement"] = TitckPublicationCatalog.GazetteSupplement;
            details["documentScope"] = "original-gazette-publication";
            details["currentRegistryUrl"] = TitckPublicationCatalog.MbsRecord;
        }
        if (row.ApprovalNumber is { } approval)
        {
            details["approvalNumber"] = approval;
            details["announcedOn"] = TitckPublicationCatalog.OctoberNoticeDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            details["documentScope"] = "announced-edition";
        }
        if (evidence?.Revision is { } revision && evidence.CoverRevision is { } cover)
        {
            details["revision"] = revision.ToString(CultureInfo.InvariantCulture);
            details["coverRevision"] = cover.ToString(CultureInfo.InvariantCulture);
        }
        return new($"{Source}:{row.Code}:{date}", Source, row.Title, row.Document.AbsoluteUri,
            "Türkiye İlaç ve Tıbbi Cihaz Kurumu", "", row.Code, date, clock.GetUtcNow(), evidence?.Sha256 ?? "",
            State: evidence?.RevisionConflict == true ? "partial" : "metadata") { Details = details };
    }

    private static bool TrySelect(string query, out Func<TitckPublication, bool> matches)
    {
        var parts = query.Split(':', 2, StringSplitOptions.TrimEntries);
        var term = SearchText.FoldTurkish(parts[^1]);
        var kind = (parts.Length == 1 ? "" : SearchText.FoldTurkish(parts[0])) switch
        {
            "" => "",
            "yonetmelik" => TitckPublicationCatalog.Regulation,
            "kilavuz" => TitckPublicationCatalog.Guidance,
            _ => null
        };
        matches = row => (string.IsNullOrEmpty(kind) || kind == row.Kind) && (term == "*" ||
            term == SearchText.FoldTurkish(row.Code) || term == row.ApprovalNumber || term == row.GazetteIssue ||
            SearchText.FoldTurkish(row.Title).Contains(term, StringComparison.Ordinal));
        return kind is not null && (term == "*" || term.Length is >= 3 and <= 120 && term.Any(char.IsLetterOrDigit));
    }

    internal static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.TitckPublicationResponse));
    internal static ResearchFailure Unverified() => new("identity-unverified", ResearchMessages.Get(ResearchMessages.TitckPublicationResponse));
}
