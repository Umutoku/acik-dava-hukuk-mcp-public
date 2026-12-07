namespace AcikDava.HukukMcp;

internal sealed class CompetitionOpenDataset(string directory, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) => Task.FromResult(
            (services.Competition ?? throw new ResearchFailure("local-data-missing",
                ResearchMessages.Get(ResearchMessages.CompetitionDatasetMissing))).Search(request, authorize, cancellation)),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "eu-competition-data";
    internal const string RefreshCommand = "competition-data-refresh";
    internal const string DatasetAddress = "https://" + OfficialBudgetHosts.EuCompetitionOpenData + "/case-data-AT.json";
    private const string FileName = "eu-competition-antitrust.json";
    private const int MaxBytes = 8 * 1024 * 1024;

    private string SnapshotPath => Path.Combine(directory, FileName);

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source)) return;
        if (!CompetitionOpenDataRecords.IsCaseNumber(query.ToUpperInvariant()))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.CompetitionDatasetQuery));
        if (filters != new SearchFilters(From: filters.From, To: filters.To) || page is < 1 or > 10)
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EuDecisionFilters));
    }

    internal async Task<int> Refresh(OfficialTransport transport, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, DatasetAddress);
        const string mediaType = "application/octet-stream";
        request.Headers.Accept.ParseAdd(mediaType);
        var bytes = await transport.Fetch(request, MaxBytes, mediaType, cancellation);
        using var snapshot = CompetitionOpenDataRecords.Open(bytes);
        var count = CompetitionOpenDataRecords.ValidateSnapshot(snapshot.RootElement);
        var path = SnapshotPath;
        var staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(staged, bytes, cancellation);
            File.Move(staged, path, overwrite: true);
            return count;
        }
        finally
        {
            File.Delete(staged);
        }
    }

    internal SearchPage Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        byte[] bytes;
        DateTimeOffset observedAt;
        try
        {
            bytes = LocalEvidenceFile.ReadFile(SnapshotPath, MaxBytes, cancellation, allowReplaceWhileReading: true);
            observedAt = File.GetLastWriteTimeUtc(SnapshotPath);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ResearchFailure("local-data-missing", ResearchMessages.Get(ResearchMessages.CompetitionDatasetMissing));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.CompetitionDatasetInvalid));
        }

        authorize();
        using var snapshot = CompetitionOpenDataRecords.Open(bytes);
        CompetitionOpenDataRecords.ValidateSnapshot(snapshot.RootElement);
        var now = clock.GetUtcNow();
        return CompetitionOpenDataRecords.Parse(snapshot.RootElement, request, observedAt > now ? now : observedAt);
    }
}
