using AcikDava.HukukMcp;

internal static class SearchRelevanceRankingChecks
{
    internal static void Run(TimeProvider clock)
    {
        var boilerplate = Document("1", "Usul incelemesi") with
        {
            Text = string.Join(' ', Enumerable.Repeat("kira", 240))
        };
        var passage = Document("2", "Konut davası") with { Text = "Uyuşmazlık KİRA BEDELİ tespiti ile ilgilidir." };
        var headline = Document("3", "Kira bedeli tespit davası");
        var actual = Rank(new("yargitay", "kira bedeli", 1, new()), boilerplate, passage, headline);
        if (!actual.Select(card => card.Document.Id).SequenceEqual([headline.Id, passage.Id, boilerplate.Id]) ||
            actual[0].Relevance is not { Level: "phrase", Basis: "metadata" } top || !top.Signals.Contains("title-phrase") ||
            actual[1].Relevance is not { Level: "phrase", Basis: "passage" } text || !text.Signals.Contains("passage-phrase") ||
            actual[2].Relevance is not { Level: "terms" })
            throw new InvalidOperationException("An incidental repeated word outranked useful title or passage evidence.");

        var wrongChamber = headline with { Court = "13. Hukuk Dairesi" };
        var rightCitation = Document("4", "Beklenen karar") with { EsasNo = "2020/123", KararNo = "2021/456" };
        wrongChamber = wrongChamber with { EsasNo = rightCitation.EsasNo, KararNo = rightCitation.KararNo };
        var exact = Rank(new("yargitay", "kira bedeli", 1,
            new(Court: "3. Hukuk Dairesi", EsasNo: "2020/123", KararNo: "2021/456", From: "2021-02-01", To: "2021-02-02")),
            wrongChamber, rightCitation);
        if (exact[0].Document.Id != rightCitation.Id ||
            exact[0].Relevance is not { Level: "exact-identifier", Basis: "metadata" } citation ||
            !citation.Signals.SequenceEqual(["identifier-match", "court-filter", "date-filter"]) ||
            exact[1].Relevance?.Level == "exact-identifier")
            throw new InvalidOperationException("The exact citation should require the supplied chamber and date criteria.");

        var law = Document("5", "6098 sayılı Kanun") with { Source = "kanun", EsasNo = "6098" };
        var articleRequest = new SearchRequest("kanun", "6098 madde 49", 1, new());
        var wrongArticle = new SourceObservation("kanun", law, new("madde 149", "Farklı madde", 1, 1, "", ""));
        var article = new SourceObservation("kanun", law with { Id = "kanun:6098:49" }, new("madde 49", "Gerçek madde", 1, 1, "", ""));
        var laws = SearchRelevanceRanking.Rank(SearchSourceCards.Build([wrongArticle, article]), [articleRequest]);
        if (laws[0].Document.Id != article.Document.Id || laws[0].Relevance?.Level != "exact-identifier" ||
            laws[1].Relevance?.Level == "exact-identifier")
            throw new InvalidOperationException("A shared law number was treated as the requested article.");

        var second = Document("6", "Başka bir konu");
        CheckWeakResults(second);
        var impossible = Document("7", "Dosya") with { DecisionDate = "21.09.6006" };
        var inflected = new SourceObservation("yargitay", second) { ReadPassage = "Manevi tazminatın hesabı" };
        var weaker = new SourceObservation("yargitay", impossible) { ReadPassage = "Manevi tazminatçı" };
        var forms = SearchRelevanceRanking.Rank(SearchSourceCards.Build([weaker, inflected]),
            [new("yargitay", "manevi tazminat", 1, new())]);
        if (forms[0].Relevance is not { Level: "terms", Score: 20 } best || !best.Signals.Contains("inflected-terms") ||
            forms[1].Relevance is not { Score: 10 })
            throw new Exception("An inflection was treated as a phrase or an arbitrary prefix as a term.");
        var evidence = new SourceObservation("yargitay", Document("8", "Dosya"), PublisherRank: 3)
            { ReadPassage = "Kararda fazla çalışma ücreti incelendi." };
        var reranked = SearchRelevanceRanking.Rank(SearchSourceCards.Build(
            [new("yargitay", impossible), new("yargitay", second), evidence]),
            [new("yargitay", "fazla çalışma", 1, new())]);
        if (reranked[0].Relevance is not { Basis: "passage" } hit || !hit.Signals.Contains("session-read") ||
            reranked[0].Evidence.Single().PublisherRank != 3 || reranked[^1].Document != impossible ||
            reranked[^1].Relevance is not { Score: 0 } last || !last.Signals.Contains("invalid-decision-date") ||
            System.Text.Json.JsonSerializer.Serialize(reranked).Contains("Kararda"))
            throw new Exception("Session passage ranking, date tie-break or evidence isolation failed.");
        var multiSource = SearchRelevanceRanking.Rank(SearchSourceCards.Build(
            [new("danistay", second), new("yargitay", headline)]),
            [new("danistay", "hiçbir isabet", 1, new()), new("yargitay", "kira bedeli", 1, new())]);
        if (multiSource[0].Relevance?.MatchedSource != "yargitay" ||
            multiSource[1].Relevance is not { Level: "publisher-order", Score: 0 })
            throw new InvalidOperationException("A cross-source list ignored match quality or invented relevance.");

        Console.WriteLine("Research ranking OK · exact identifiers · title/passage signals · Turkish word comparison · publisher fallback");

        SearchDocument Document(string id, string title) =>
            new("bedesten:" + id, "yargitay", title, "https://mevzuat.adalet.gov.tr/ictihat/" + id,
                "3. Hukuk Dairesi", "", "", "01.02.2021", clock.GetUtcNow());
    }

    private static void CheckWeakResults(SearchDocument document)
    {
        var guidance = new OfficialSourceGuidance(OfficialSource.ReadCatalog());
        var filters = new SearchFilters(Court: "3. Hukuk Dairesi", From: "2021-01-01", To: "2021-12-31");
        var request = new SearchRequest("yargitay", "kira tespit davası", 2, filters);
        var alternative = request with { Page = 1, Query = "kira bedelinin tespiti" };
        var miss = new SourceObservation(request.Source, document) { ReadPassage = "İşçinin ücret talebi." };
        BatchSearchRefinement.Plan Plan(string? text, bool more = false, bool approved = false) =>
            BatchSearchRefinement.Build([new(request, "ok", [miss with { ReadPassage = text }], more, more)],
                guidance, candidate => approved && candidate == alternative);

        var review = Plan(miss.ReadPassage);
        if (review.ReadySearches.Count != 0 || review.ReviewSearches.Single() != alternative ||
            review.Candidates.Single().Reason != "no-topic-evidence" ||
            Plan(miss.ReadPassage, approved: true).ReadySearches.Single() != alternative ||
            Plan(miss.ReadPassage, more: true).Status != "continue-first" ||
            Plan(null).Candidates.Count != 0 || Plan(new string('a', 20_001)).Candidates.Count != 0 ||
            Plan("Kira tespit davası").Candidates.Count != 0)
            throw new Exception("Weak evidence lost approval, pagination, filters or coverage safeguards.");
    }

    private static IReadOnlyList<SearchSourceCard> Rank(SearchRequest request, params SearchDocument[] documents) =>
        SearchRelevanceRanking.Rank(SearchSourceCards.Build(
            documents.Select(document => new SourceObservation(request.Source, document))), [request]);
}
