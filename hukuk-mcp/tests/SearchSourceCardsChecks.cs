using AcikDava.HukukMcp;

internal static class SearchSourceCardsChecks
{
    internal static void Run(TimeProvider clock)
    {
        var first = new SearchDocument("bedesten:11", "yargitay", "Dava", "https://mevzuat.adalet.gov.tr/ictihat/11",
            "3. Hukuk Dairesi", "2020/123", "2020/456", "01.02.2020", clock.GetUtcNow());
        var portal = first with { Source = "yargitay-portal", Id = "yargitay-portal:11",
            Url = "https://karararama.yargitay.gov.tr/kararlar/11", Court = "YARGITAY 3. Hukuk Dairesi", DecisionDate = "2020-02-01" };
        var otherChamber = portal with { Id = "yargitay-portal:12", Court = "13. Hukuk Dairesi" };
        var otherDate = portal with { Id = "yargitay-portal:13", DecisionDate = "2020-02-02" };
        var missingCitation = portal with { Id = "yargitay-portal:14", EsasNo = "" };
        var cards = SearchSourceCards.Build(
            [new("yargitay-portal", portal), new("bedesten", first), new("yargitay", first),
             new("yargitay-portal", otherChamber), new("yargitay-portal", otherDate), new("yargitay-portal", missingCitation)]);
        if (cards.Count != 4 || cards[0].Document.Id != first.Id || cards[0].Evidence.Count != 3 ||
            cards[0].Evidence.Select(evidence => evidence.Document.Url).Distinct().Count() != 2)
            throw new Exception("Decision deduplication lost authority, date, or alternate evidence.");

        var conflictingHashes = SearchSourceCards.Build(
            [new("yargitay", first with { Sha256 = new string('a', 64) }),
             new("yargitay-portal", portal with { Sha256 = new string('b', 64) }), new("bedesten", first)]);
        if (conflictingHashes.Count != 3)
            throw new Exception("Unverified metadata joined conflicting document versions.");
        var conflictingCitation = first with { DecisionDate = "2020-02-02" };
        if (SearchSourceCards.Build([new("bedesten", first), new("yargitay", conflictingCitation)]).Count != 2)
            throw new Exception("A shared stable ID joined conflicting dated citations.");

        var sameIdWithoutDate = first with { DecisionDate = "" };
        var conflictingGroups = SearchSourceCards.Build(
            [new("bedesten", first), new("yargitay", conflictingCitation), new("bedesten", sameIdWithoutDate)]);
        if (conflictingGroups.Count != 3 || conflictingGroups.Any(card => card.Evidence.Count != 1))
            throw new Exception("An incomplete stable ID joined two groups with conflicting citations.");

        var sharedKeys = SearchSourceCards.Build(
            [new("yargitay", first), new("yargitay", first), new("yargitay-portal", portal)]);
        if (sharedKeys.Count != 1 || sharedKeys[0].Evidence.Count != 3)
            throw new Exception("One candidate identified by both keys was treated as two conflicting groups.");

        var article = first with { Source = "kanun", Id = "kanun:6098:madde 49" };
        var samePdfOtherArticle = article with { Id = "kanun:6098:madde 50" };
        if (SearchSourceCards.Build([new("kanun", article), new("kanun", samePdfOtherArticle)]).Count != 2)
            throw new Exception("A common PDF link merged different articles.");
        SearchRelevanceRankingChecks.Run(clock);
        Console.WriteLine("Research cards OK · source ID and exact citation · conflicting hash, chamber, date, article preserved");
    }
}
