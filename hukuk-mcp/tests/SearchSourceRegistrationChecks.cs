using System.Text.Json;
using AcikDava.HukukMcp;

internal static class SearchSourceRegistrationChecks
{
    internal static void Run()
    {
        var searchable = OfficialSource.ReadCatalog().Where(source => source.StandaloneAccess == "approved-search");
        foreach (var source in searchable)
        {
            if (SearchSources.Find(source.Id)?.Execute is null)
                throw new InvalidOperationException($"No search handler for {source.Id}.");
        }

        if (SearchSources.Find(ReferencePublicationSources.EuTransposition) is not { Execute: null } ||
            SearchSources.Find("unknown-source") is not null ||
            !ReferenceEquals(SearchSources.Find("bedesten"), SearchSources.Find("yargitay")))
            throw new InvalidOperationException("Source selection drifted.");

        var dates = new SearchFilters(From: "2024-01-01", To: "2024-12-31");
        var bedesten = new SearchRequest("bedesten", "kira", 1, dates);
        var direct = bedesten with { Source = "yargitay-portal" };
        var norm = new SearchRequest("aym-norm", "yetki", 1, new(EsasNo: "2024/1", KararNo: "2024/2"));
        if (SearchCacheKey.From(bedesten) != SearchCacheKey.From(bedesten with { Filters = new() }) ||
            SearchCacheKey.From(direct) == SearchCacheKey.From(direct with { Filters = new() }) ||
            SearchCacheKey.From(norm) is not { EsasNo: "2024/1", KararNo: "2024/2", UpstreamFilters: null })
            throw new InvalidOperationException("Remote and local search cache scopes drifted.");

        Reject("""{"source":"bedesten","query":"kira","filters":{"issueNumber":33400}}""", "unsupported-filter");
        Reject("""{"source":"bedesten","query":"kira","filters":{"articleFrom":"1"}}""", "unsupported-filter");
        Reject("""{"source":"kyb","query":"ki"}""", "invalid-query");
        Reject("""{"source":"uyap-emsal","query":"kira","page":2}""", "unsupported-filter");
        Reject("""{"source":"kanun","query":"kira","filters":{"lawNumber":"6100"}}""", "invalid-query");
        Console.WriteLine("Search registration OK · advertised handlers · manual route · shared filters · cache scope");
    }

    private static void Reject(string json, string code)
    {
        using var input = JsonDocument.Parse(json);
        try
        {
            SearchRequest.Parse(input.RootElement);
        }
        catch (ResearchFailure error) when (error.Code == code)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {code}: {json}");
    }
}
