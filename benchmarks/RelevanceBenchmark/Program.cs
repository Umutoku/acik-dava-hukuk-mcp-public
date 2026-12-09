using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcikDava.HukukMcp;

if (args is ["--case-evidence"])
{
    CaseResearchEvidenceChecks.Run();
    return 0;
}

if (args is ["--scale"])
{
    MergeRankScaleBenchmark.Run();
    return 0;
}

if (args is not [var fixturePath])
{
    Console.Error.WriteLine("Kullanım: RelevanceBenchmark <relevance-v1.json> veya --case-evidence veya --scale");
    return 2;
}

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    WriteIndented = true
};
var corpus = JsonSerializer.Deserialize<FixtureCorpus>(File.ReadAllText(fixturePath), json);
if (corpus is not { Version: 1, Cases.Length: > 0 } ||
    corpus.Cases.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != corpus.Cases.Length)
    throw new InvalidDataException("Alaka test verisi sürümü veya senaryoları geçersiz.");

var results = corpus.Cases.Select(Run).ToArray();
var timing = results.SelectMany(result => result.Timing).Order().ToArray();
Console.WriteLine(JsonSerializer.Serialize(new
{
    corpus.Version,
    scope = "synthetic-ranking-only",
    topK = FixtureBenchmark.TopK,
    scenarios = results.Length,
    passed = results.Count(result => result.Passed),
    baselineHitsAt5 = results.Sum(result => result.Baseline.Hits),
    rankedHitsAt5 = results.Sum(result => result.Ranked.Hits),
    labeledRelevantRecords = results.Sum(result => result.ExpectedRelevantIds.Length),
    sourceCoverage = results.GroupBy(result => result.Category)
        .ToDictionary(group => group.Key, group => group.Count(result => result.FixtureCoversRequests)),
    rankerMilliseconds = new
    {
        samples = timing.Length,
        p50 = Round(Percentile(timing, 0.50)),
        p95 = Round(Percentile(timing, 0.95))
    },
    cases = results
}, json));
return results.All(result => result.Passed) ? 0 : 1;

static ScenarioResult Run(FixtureCase scenario)
{
    var requests = scenario.Requests.Select(input =>
    {
        var wire = SearchBatchInput.ToWire(new(input.Source, input.Query, 1, input.Filters ?? new SearchFilters()));
        return SearchRequest.Parse(wire);
    }).ToArray();
    var ids = requests.Select(request => request.Source).ToHashSet(StringComparer.Ordinal);
    var coverage = scenario.Observations.Select(document => document.Source).ToHashSet(StringComparer.Ordinal);
    var observed = new DateTimeOffset(2040, 12, 8, 0, 0, 0, TimeSpan.Zero);
    var cards = SearchSourceCards.Build(scenario.Observations.Select(item => new SourceObservation(item.Source,
        new SearchDocument(item.Id, item.Source, item.Title, "https://example.invalid/fixture/" + Uri.EscapeDataString(item.Id),
            item.Court ?? "", item.EsasNo ?? "", item.KararNo ?? "", item.DecisionDate ?? "", observed, Text: item.Text ?? ""),
        item.ArticleAddress is { } address ? new StatuteArticle(address, item.Text ?? "", 1, 1, "", "") : null)));
    var expected = scenario.ExpectedRelevantIds.ToHashSet(StringComparer.Ordinal);
    if (ids.Count == 0 || ids.Count != requests.Length || expected.Count == 0 ||
        expected.Count != scenario.ExpectedRelevantIds.Length ||
        scenario.MinimumHitsAt5 is < 1 or > FixtureBenchmark.TopK || scenario.MinimumHitsAt5 > expected.Count ||
        !expected.IsSubsetOf(cards.Select(card => card.Document.Id)) ||
        scenario.ExpectedFirstId is { } first && !expected.Contains(first) ||
        !coverage.IsSubsetOf(ids))
        throw new InvalidDataException($"Alaka senaryosunun kaynakları veya beklenen kayıtları geçersiz: {scenario.Id}");

    var ranked = SearchRelevanceRanking.Rank(cards, requests);
    var timing = new double[FixtureBenchmark.SamplesPerScenario];
    for (var i = 0; i < timing.Length; i++)
    {
        var start = Stopwatch.GetTimestamp();
        SearchRelevanceRanking.Rank(cards, requests);
        timing[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
    var baselineScore = Score(cards, expected);
    var rankedScore = Score(ranked, expected);
    var covers = ids.SetEquals(coverage);
    var passed = covers && rankedScore.Hits >= scenario.MinimumHitsAt5 &&
        (scenario.ExpectedFirstId is null || rankedScore.TopIds.FirstOrDefault() == scenario.ExpectedFirstId);
    return new(scenario.Id, scenario.Category, scenario.Question, scenario.ExpectedRelevantIds,
        scenario.ExpectedFirstId, scenario.MinimumHitsAt5, ids.Count, coverage.Count, covers,
        cards.Count, baselineScore, rankedScore, passed, timing);
}

static TopScore Score(IEnumerable<SearchSourceCard> cards, HashSet<string> expected)
{
    var ids = cards.Take(FixtureBenchmark.TopK).Select(card => card.Document.Id).ToArray();
    var hits = ids.Count(expected.Contains);
    return new(hits, ids,
        ids.Length == 0 ? 0 : Round((double)hits / ids.Length),
        Round((double)hits / expected.Count));
}

static double Percentile(double[] sorted, double fraction) => sorted[(int)Math.Ceiling(sorted.Length * fraction) - 1];
static double Round(double number) => Math.Round(number, 4);

internal static class FixtureBenchmark
{
    internal const int TopK = 5;
    internal const int SamplesPerScenario = 51;
}

internal sealed record FixtureCorpus(int Version, FixtureCase[] Cases);
internal sealed record FixtureCase(string Id, string Category, string Question, FixtureRequest[] Requests,
    FixtureObservation[] Observations, string[] ExpectedRelevantIds, int MinimumHitsAt5, string? ExpectedFirstId = null);
internal sealed record FixtureRequest(string Source, string Query, SearchFilters? Filters = null);
internal sealed record FixtureObservation(string Id, string Source, string Title, string? Text = null, string? Court = null,
    string? EsasNo = null, string? KararNo = null, string? DecisionDate = null, string? ArticleAddress = null);
internal sealed record TopScore(int Hits, string[] TopIds, double Precision, double Recall);
internal sealed record ScenarioResult(string Id, string Category, string Question, string[] ExpectedRelevantIds,
    string? ExpectedFirstId, int MinimumHitsAt5, int RequestedSources, int ObservedSources, bool FixtureCoversRequests,
    int CandidateCards, TopScore Baseline, TopScore Ranked, bool Passed, [property: JsonIgnore] double[] Timing);
