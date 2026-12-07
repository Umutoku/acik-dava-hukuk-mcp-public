using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class PublicCacheStore(string directory)
{
    private const int SchemaVersion = 1;
    private const int MaxRecordBytes = 16 * 1024;
    private const string RecordExtension = ".entry";
    private const string WriterLock = ".writer.lock";
    private const int WriterAttempts = 20;
    internal const string DirectoryOption = "--public-cache-directory";
    internal const int MaximumResults = 100;
    private static readonly Lazy<HashSet<string>> LinkHosts = new(() => OfficialBudgetHosts.Hosts
        .Concat(OfficialSource.ReadCatalog().Select(source => new Uri(source.Url).IdnHost))
        .ToHashSet(StringComparer.Ordinal));

    internal async Task Observe(IEnumerable<PublicCacheRecord> records, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var selected = records.Where(Valid).ToArray();
        if (selected.Length == 0)
            return;
        try
        {
            if (!Directory.Exists(directory))
            {
                LocalEvidenceFile.RequireRegularDirectory(Path.GetDirectoryName(directory)!);
                Directory.CreateDirectory(directory);
            }
            LocalEvidenceFile.RequireRegularDirectory(directory);
            using var writer = await AcquireWriter(cancellation);
            if (writer is null)
                return;
            foreach (var source in selected)
            {
                cancellation.ThrowIfCancellationRequested();
                var path = Path.Combine(directory, Key(source) + RecordExtension);
                var previous = ReadRecord(path);
                if (previous is not null && (previous == source || previous.RetrievedAt > source.RetrievedAt ||
                    SameMetadataWithStrongerEvidence(previous, source)))
                    continue;
                WriteRecord(path, source, cancellation);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Public retrieval remains available if the optional local directory cannot be written.
        }
    }

    internal PublicCacheSnapshot List(string query, CancellationToken cancellation)
    {
        try
        {
            try { LocalEvidenceFile.RequireRegularDirectory(directory); }
            catch (DirectoryNotFoundException) { return new([], 0, 0); }
            catch (FileNotFoundException) { return new([], 0, 0); }

            var folded = SearchText.FoldTurkish(query);
            var matches = new List<PublicCacheRecord>();
            var skipped = 0;
            foreach (var path in Directory.EnumerateFiles(directory, "*" + RecordExtension))
            {
                cancellation.ThrowIfCancellationRequested();
                var record = ReadRecord(path);
                if (record is null)
                    skipped++;
                else if (folded.Length == 0 || Matches(record, folded))
                    matches.Add(record);
            }
            return new(matches.OrderByDescending(record => record.RetrievedAt).ThenBy(record => record.Source, StringComparer.Ordinal)
                .ThenBy(record => record.Id, StringComparer.Ordinal).Take(MaximumResults).ToArray(), matches.Count, skipped);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ResearchFailure("cache-unavailable", ResearchMessages.Get(ResearchMessages.PublicCacheUnavailable));
        }
    }

    private async Task<FileStream?> AcquireWriter(CancellationToken cancellation)
    {
        var path = Path.Combine(directory, WriterLock);
        for (var attempt = 0; attempt < WriterAttempts; attempt++)
        {
            cancellation.ThrowIfCancellationRequested();
            if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                return null;
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None); }
            catch (IOException) when (attempt < WriterAttempts - 1) { await Task.Delay(25, cancellation); }
        }
        return null;
    }

    private static void WriteRecord(string path, PublicCacheRecord record, CancellationToken cancellation)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(new Envelope(SchemaVersion, record, Digest(record)), LocalSearchRequest.Wire);
        if (data.Length > MaxRecordBytes)
            return;
        var staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(data);
                stream.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            File.Move(staged, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(staged))
                File.Delete(staged);
        }
    }

    private static PublicCacheRecord? ReadRecord(string path)
    {
        try
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (!LocalEvidenceFile.IsLowerSha256(name) || ReadBounded(path, MaxRecordBytes) is not { } data)
                return null;
            var envelope = JsonSerializer.Deserialize<Envelope>(LocalEvidenceFile.JsonBytes(data), LocalSearchRequest.Wire);
            return envelope is { Version: SchemaVersion, Record: { } record } &&
                Valid(record) && name == Key(record) && envelope.Digest == Digest(record)
                ? record : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    internal static byte[]? ReadBounded(string path, int maximum)
    {
        if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory | FileAttributes.Device)) != 0)
            return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (stream.Length is <= 0 || stream.Length > maximum)
            return null;
        var result = new byte[stream.Length];
        stream.ReadExactly(result);
        return stream.ReadByte() == -1 ? result : null;
    }

    private static bool SameMetadataWithStrongerEvidence(PublicCacheRecord previous, PublicCacheRecord current) =>
        previous.Sha256.Length > 0 && current.Sha256.Length == 0 &&
        previous with { RetrievedAt = current.RetrievedAt, Sha256 = "", State = current.State, Version = current.Version } == current;

    private static bool Matches(PublicCacheRecord record, string query) =>
        new[] { record.Id, record.Source, record.Title, record.Court, record.EsasNo, record.KararNo, record.DecisionDate }
            .Any(field => SearchText.FoldTurkish(field).Contains(query, StringComparison.Ordinal));

    private static bool Valid(PublicCacheRecord record) =>
        LocalSearchRequest.SafeText(record.Id, 300) && LocalSearchRequest.SafeText(record.Source, 80) &&
        LocalSearchRequest.SafeText(record.Title, 1024) && LocalSearchRequest.SafeText(record.State, 120) &&
        LocalSearchRequest.SafeText(record.Kind, 80) &&
        record.Url is { Length: <= 3072 } && Uri.TryCreate(record.Url, UriKind.Absolute, out var url) &&
        url is { Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0 } && LinkHosts.Value.Contains(url.IdnHost) &&
        Optional(record.Court, 180) && Optional(record.EsasNo, 80) && Optional(record.KararNo, 80) &&
        Optional(record.DecisionDate, 50) && (record.Sha256 == "" || LocalEvidenceFile.IsLowerSha256(record.Sha256)) &&
        record.RetrievedAt != default && record.Version >= 0;

    private static bool Optional(string? value, int limit) =>
        value is not null && (value.Length == 0 || LocalSearchRequest.SafeText(value, limit));

    internal static string Digest<T>(T value) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, LocalSearchRequest.Wire)));

    private static string Key(PublicCacheRecord record) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(record.Source + "\n" + record.Id)));

    private sealed record Envelope(int Version, PublicCacheRecord Record, string Digest);
}

internal sealed record PublicCacheSnapshot(PublicCacheRecord[] Records, int Total, int Skipped);

internal sealed record PublicCacheRecord(string Id, string Source, string Title, string Url, string Court,
    string EsasNo, string KararNo, string DecisionDate, DateTimeOffset RetrievedAt, string Sha256, string State, int Version, string Kind)
{
    internal static PublicCacheRecord From(SearchDocument item) =>
        new(item.Id, item.Source, item.Title, item.Url, item.Court, item.EsasNo, item.KararNo, item.DecisionDate,
            item.RetrievedAt, item.Sha256, item.State, item.Version,
            item.LegislationType ?? (item.Court.Length > 0 ? "decision" : "metadata"));

    internal static IEnumerable<PublicCacheRecord> From(InstitutionRequest input, OfficialPublicReadResult receipt)
    {
        if (!DateTimeOffset.TryParse(receipt.RetrievedAt, System.Globalization.CultureInfo.InvariantCulture, out var retrievedAt))
            yield break;
        var documents = new[] { receipt.Document }.Concat(receipt.RelatedDocuments ?? []).ToArray();
        foreach (var item in documents)
        {
            var url = item.SourceUrl ?? receipt.Url;
            var identity = item.Celex ?? item.Ecli ?? input.Identifier;
            if (item.Celex is null && item.Ecli is null && documents.Length > 1)
                identity += ":" + PublicCacheStore.Digest(new { url, item.Kind, item.Date, item.Title })[..16];
            yield return new(input.Source + ":" + identity, input.Source, item.Title, url, "",
                item.Number, "", item.Date, retrievedAt, receipt.Sha256, item.Coverage, 0, item.Kind);
        }
    }
}
