using System.Security.Cryptography;
using static AcikDava.HukukMcp.PublicInstitutionPublications;

namespace AcikDava.HukukMcp;

internal sealed class PublicInstitutionPublicationSearch(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new PublicInstitutionPublicationSearch(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    private const string Scope = "official-institution-publication-selection";
    private const int DirectoryLimit = 2 * 1024 * 1024;
    private const int PageSize = 10;

    internal static bool Supports(string? source) => Find(source) is not null;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (query != "*" && query.Trim().Length < 2)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.PublicInstitutionPublicationQuery));
        if ((filters with { From = null, To = null } != new SearchFilters()) ||
            source == JudicialAssistance && (filters.From is not null || filters.To is not null))
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.PublicInstitutionPublicationFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        var directory = Find(input.Source) ?? throw PublicInstitutionPublicationReader.Changed();
        using var request = new HttpRequestMessage(HttpMethod.Get, directory.Url);
        var bytes = await transport.Fetch(request, DirectoryLimit, RightsDecisionSearchClient.Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var rows = PublicInstitutionPublicationReader.Read(input.Source, directory, bytes);
        var selected = rows.Where(row => Matches(input.Query, row) && InRange(input.Filters, row.Date)).ToArray();
        var digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var now = clock.GetUtcNow();
        var results = selected.Skip((input.Page - 1) * PageSize).Take(PageSize).Select(row =>
        {
            var details = new Dictionary<string, string>
            {
                ["documentKind"] = row.Kind, ["publicationNumber"] = row.Number,
                ["proof"] = "official-publication-index", ["evidenceUrl"] = directory.Url, ["evidenceSha256"] = digest
            };
            if (row.DateMeaning.Length > 0)
                details["dateMeaning"] = row.DateMeaning;

            return new SearchDocument($"{input.Source}:{row.Number}", input.Source, row.Title, row.Url.AbsoluteUri,
                directory.Publisher, row.Number, "", row.Date, now,
                row.Url.AbsoluteUri == directory.Url ? digest : "", row.Excerpt,
                row.Excerpt.Length == 0 ? "metadata" : "excerpt") { Details = details };
        }).ToArray();
        return new(results, selected.Length, PageSize, SearchScope: Scope, HasMore: selected.Length > input.Page * PageSize);
    }

    private static bool Matches(string query, InstitutionPublication row)
    {
        if (query == "*")
            return true;
        if (query.Contains(" / ", StringComparison.Ordinal))
            return SearchText.FoldTurkish(row.Number) == SearchText.FoldTurkish(query);
        if (query.Contains('/') && query.All(character => char.IsAsciiDigit(character) || character == '/'))
            return row.Number == query || row.Number.StartsWith(query + " EK-", StringComparison.Ordinal);
        var text = SearchText.FoldTurkish($"{row.Number} {row.Title} {row.Excerpt}");
        return SearchText.FoldTurkish(query).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(term => text.Contains(term, StringComparison.Ordinal));
    }

    private static bool InRange(SearchFilters filters, string value)
    {
        var hasFrom = SearchRequest.TryDate(filters.From, out var from);
        var hasTo = SearchRequest.TryDate(filters.To, out var to);
        return !hasFrom && !hasTo || SearchRequest.TryDate(value, out var day) &&
            (!hasFrom || day >= from) && (!hasTo || day <= to);
    }
}
