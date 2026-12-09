using System.Diagnostics;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class MergeRankScaleBenchmark
{
    private const int Warmups = 3;
    private const int Samples = 15;
    private const string Source = "yargitay";
    private const string Query = "kira bedeli";
    private static readonly int[] Sizes = [50, 200, 600];
    private static readonly DateTimeOffset Observed = new(2040, 12, 8, 0, 0, 0, TimeSpan.Zero);

    internal static void Run()
    {
        var scenarios = Sizes.Select(Measure).ToArray();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            scope = "synthetic-distinct-citations-local-merge-and-rank",
            warmups = Warmups,
            samplesPerSize = Samples,
            scenarios
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
    }

    private static ScaleResult Measure(int size)
    {
        var items = Enumerable.Range(1, size).Select(number => new SourceObservation(Source,
            new SearchDocument($"bedesten:{number}", Source,
                number == size ? "Kira bedeli tespiti" : "Usul yönünden inceleme",
                $"https://example.invalid/fixture/{number}", "3. Hukuk Dairesi",
                $"2020/{number}", $"2021/{number}", "01.02.2021", Observed))).ToArray();
        SearchRequest[] requests = [new(Source, Query, 1, new())];

        var mergeTimes = new double[Samples];
        var rankTimes = new double[Samples];
        for (var sample = -Warmups; sample < Samples; sample++)
        {
            var started = Stopwatch.GetTimestamp();
            var cards = SearchSourceCards.Build(items);
            var merged = Stopwatch.GetTimestamp();
            var ranked = SearchRelevanceRanking.Rank(cards, requests);
            var finished = Stopwatch.GetTimestamp();
            if (cards.Count != size || ranked.Count != size ||
                ranked[0].Document.Id != items[^1].Document.Id)
                throw new InvalidOperationException($"Ölçek senaryosu geçersiz: {size}");
            if (sample < 0)
                continue;

            mergeTimes[sample] = Stopwatch.GetElapsedTime(started, merged).TotalMilliseconds;
            rankTimes[sample] = Stopwatch.GetElapsedTime(merged, finished).TotalMilliseconds;
        }

        // The fixture uses distinct source IDs and citations. The indexed lookup produces no candidate groups.
        var unindexedGroupComparisons = (long)size * (size - 1) / 2;
        return new(size, unindexedGroupComparisons, Summarize(mergeTimes), Summarize(rankTimes));
    }

    private static DurationSummary Summarize(double[] measurements)
    {
        Array.Sort(measurements);
        return new(Percentile(0.50), Percentile(0.95));

        double Percentile(double fraction) =>
            Math.Round(measurements[(int)Math.Ceiling(measurements.Length * fraction) - 1], 4);
    }

    private sealed record ScaleResult(int Observations, long UnindexedGroupComparisons,
        DurationSummary MergeMilliseconds, DurationSummary RankMilliseconds);

    private sealed record DurationSummary(double P50, double P95);
}
