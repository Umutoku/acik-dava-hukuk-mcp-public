using AcikDava.HukukMcp;

internal static class StatuteCitationHandoffChecks
{
    internal static void Run()
    {
        const string locator = "6100 madde 43";
        const string day = "2024-06-01";
        var hash = new string('b', 64);
        var source = new SearchDocument("kanun:6100", "kanun", "Hukuk Muhakemeleri Kanunu",
            "https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6100.pdf", "", "6100", "", "",
            DateTimeOffset.UtcNow, hash, "Sentetik madde metni.");
        var article = new StatuteArticle("madde 43", source.Text, 8, 8, new string('a', 64), "end");
        var current = new PublicSearchResult("ok", "", [source], "official-pdf-article", article, 1, false, true,
            source.RetrievedAt, null);
        var currentRequest = new SearchRequest(LegislativeSources.Law, locator, 1, new());
        var currentArgs = PublicCitationVerifier.StatuteArguments(currentRequest, current);
        if (currentArgs is null || CitationRequest.Parse(currentArgs.Value).Claims.Single() is not
            { Kind: CitationRequest.Statute, Identifier: locator, AsOf: null, Sha256: var currentHash } || currentHash != hash)
            throw new InvalidOperationException("Current article handoff lost the exact identifier or PDF evidence.");

        var historicalRequest = new SearchRequest(LegislativeSources.History, locator, 1, new(EffectiveOn: day));
        var historical = current with
        {
            Sources = [source with { State = "historical-version", Details = new Dictionary<string, string> { ["asOf"] = day } }],
            Article = null
        };
        var historyArgs = PublicCitationVerifier.StatuteArguments(historicalRequest, historical);
        if (historyArgs is null || CitationRequest.Parse(historyArgs.Value).Claims.Single() is not
            { Kind: CitationRequest.Statute, Identifier: locator, AsOf: day, Sha256: var historicalHash } || historicalHash != hash)
            throw new InvalidOperationException("Historical handoff lost the exact date or recomputed evidence.");

        if (PublicCitationVerifier.StatuteArguments(historicalRequest with { Filters = new(EffectiveOn: "2024-05-31") }, historical) is not null ||
            PublicCitationVerifier.StatuteArguments(currentRequest, current with { Stale = true }) is not null ||
            PublicCitationVerifier.StatuteArguments(currentRequest, current with { Article = null }) is not null ||
            PublicCitationVerifier.StatuteArguments(currentRequest with { Query = "yönetmelik 2024", Filters = new(SearchIn: "content") }, current) is not null)
            throw new InvalidOperationException("Search emitted a handoff without verified exact article scope.");
        Console.WriteLine("Statute handoff OK · exact source hash and effective date · partial, stale and broad results omit citation arguments");
    }
}
