using System.Security.Cryptography;
using System.Text;
using AcikDava.HukukMcp;

internal static class StatuteHistoryCorpusChecks
{
    internal static async Task Run()
    {
        const string passage = "Sentetik tarihsel tebliğ ve dava süresi.";
        const string published = "https://www.resmigazete.gov.tr/eskiler/2024/03/20240312-1.htm";
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(passage)));
        var row = new SearchDocument("sample-history", LegislativeSources.History, "HMK 43/2", published, "", "6100", "",
            "2024-03-12", DateTimeOffset.UnixEpoch, hash, passage, "historical-version")
        {
            Details = new Dictionary<string, string>
            {
                ["asOf"] = "2024-06-01", ["effectiveThrough"] = "2024-06-01",
                ["passageSha256"] = hash, ["textProvenance"] = "locally-reconstructed-from-official-texts"
            }
        };

        var root = Directory.CreateTempSubdirectory("hukuk-history-corpus-");
        try
        {
            var output = Path.Combine(root.FullName, "approved");
            string[] args = [StatuteHistoryCorpus.Command, "--state-directory", root.FullName, "--approve-output",
                output, "--query", "6100 madde 43", "--effective-on", "2024-06-01"];
            var parsed = StatuteHistoryCorpus.Parse(args);
            if (parsed.Directory != output || parsed.Request.Filters.EffectiveOn != "2024-06-01")
                throw new InvalidOperationException("Missing local corpus query or approved output.");
            args[3] = "--target";
            ExpectFailure("invalid-target", () => StatuteHistoryCorpus.Parse(args));
            ExpectFailure("needs-review", () => StatuteHistoryCorpus.Save(output, row with { Text = "Changed" }, CancellationToken.None));
            if (Directory.Exists(output))
                throw new InvalidOperationException("A rejected history export created a directory.");

            StatuteHistoryCorpus.Save(output, row, CancellationToken.None);
            ExpectFailure("invalid-target", () => StatuteHistoryCorpus.Save(output, row, CancellationToken.None));
            var search = new LocalSearchIndex(Path.Combine(output, StatuteHistoryCorpus.ManifestName), LocalCorpus.Public);
            var hits = await search.Search(new LocalSearchRequest("tarihsel tebliğ", SourceLabel: StatuteHistoryCorpus.SourceLabel),
                CancellationToken.None);
            var hit = hits.Hits.Single();
            if (hit.SourceUrl != published || !hit.Passage.Contains(passage, StringComparison.Ordinal))
                throw new InvalidOperationException("Expected source and passage in offline history.");

            File.AppendAllText(Path.Combine(output, StatuteHistoryCorpus.DocumentName), "file changed");
            if ((await search.Search(new LocalSearchRequest("tarihsel"), CancellationToken.None)).Hits.Length != 0)
                throw new InvalidOperationException("A changed local corpus record reached the warm index.");
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static void ExpectFailure(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
