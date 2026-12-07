using System.Security.Cryptography;

namespace AcikDava.HukukMcp;

internal sealed class ReferencePublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        ReferencePublicationSources.Supports,
        static (services, request, authorize, cancellation) =>
            new ReferencePublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All,
        AppliesEffectiveDate: true);

    private const int MaximumBytes = 8 * 1024 * 1024;
    internal const string Scope = "official-reference-publication";
    private const string Excerpt = "excerpt";

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!ReferencePublicationSources.Supports(source))
            return;
        var supported = source == ReferencePublicationSources.Ecfr || ReferencePublicationSources.Fixed(source)?.EffectiveDate.Length > 0
            ? filters with { EffectiveOn = null }
            : filters;
        if (supported != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.ReferencePublicationFilters));
        if (page != 1 || ReferencePublicationSources.Resolve(source, query, filters) is null ||
            filters.EffectiveOn is not null && !SearchRequest.TryDate(filters.EffectiveOn, out _))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.ReferencePublicationQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        Validate(input.Source, input.Query, input.Page, input.Filters);
        var publication = ReferencePublicationSources.Resolve(input.Source, input.Query, input.Filters)
            ?? throw ReferencePublicationReader.Changed();
        var fixedPublication = ReferencePublicationSources.Fixed(input.Source) is not null;
        if (fixedPublication && input.Filters.EffectiveOn is { } day &&
            !day.StartsWith(publication.EffectiveDate[..4] + "-", StringComparison.Ordinal))
            return new([], 0, 1, SearchScope: Scope);

        using var request = new HttpRequestMessage(HttpMethod.Get, publication.Address);
        request.Headers.Accept.ParseAdd(publication.MediaType);
        var bytes = await transport.Fetch(request, MaximumBytes, publication.MediaType, cancellation, authorize,
            publication.MediaType == ReferencePublicationSources.Html ? RightsDecisionDocument.RequiresVerification : null);
        var (title, text) = ReferencePublicationReader.Read(input.Source, publication, bytes, cancellation);
        if (fixedPublication && !Matches(input.Query, publication, text))
            return new([], 0, 1, SearchScope: Scope);
        var details = new Dictionary<string, string> { ["proof"] = Scope, ["officialIdentifier"] = publication.Identifier };
        Add("gazetteIssue", publication.GazetteIssue);
        Add("effectiveOn", publication.EffectiveDate);
        Add("versionDate", publication.VersionDate);
        if (input.Source == ReferencePublicationSources.ConsumerThreshold)
        {
            details["thresholdTry"] = publication.EvidenceMarker.Replace(".", "", StringComparison.Ordinal);
            details["comparison"] = "strictly-below";
        }
        var digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var id = publication.VersionDate.Length == 0 ? publication.Identifier : publication.Identifier + "@" + publication.VersionDate;
        var row = new SearchDocument(input.Source + ":" + id, input.Source, title, publication.Address.AbsoluteUri,
            publication.Publisher, publication.Identifier, "", publication.PublicationDate, clock.GetUtcNow(), digest, text, Excerpt)
        { Details = details };
        return new([row], 1, 1, SearchScope: Scope);

        void Add(string key, string value)
        {
            if (value.Length > 0)
                details.Add(key, value);
        }

    }

    private static bool Matches(string query, ReferencePublication publication, string text)
    {
        if (query == "*")
            return true;
        var haystack = SearchText.FoldTurkish(publication.Identifier + " " + publication.Title + " " + text);
        return SearchText.FoldTurkish(query).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => haystack.Contains(word, StringComparison.Ordinal));
    }
}
