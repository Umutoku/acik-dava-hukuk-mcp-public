namespace AcikDava.HukukMcp;

internal sealed class LocalSearchIndex(string manifest, LocalCorpus corpus)
{
    private const int MaximumTextLength = 120_000;
    private const int Window = 720;
    private const int Overlap = 160;
    private const int VectorSize = 1024;
    private const double MinimumCosine = 0.15;
    private readonly string directory = Path.GetDirectoryName(manifest)!;
    private readonly Dictionary<string, IndexedDocument> documents = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim gate = new(1);
    internal LocalCorpus Corpus { get; } = corpus;

    internal LocalBulletinResult SearchBulletins(LocalSearchRequest request, LocalBulletinRange range, CancellationToken cancellation) =>
        LocalBulletinSearch.Read(manifest, request, range, cancellation);

    internal async Task<LocalSearchResult> Search(LocalSearchRequest request, CancellationToken cancellation)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            var (grants, hash) = LocalIndexManifest.Open(manifest, Corpus, cancellation);
            var allowed = grants.ToDictionary(grant => grant.Id, StringComparer.Ordinal);
            foreach (var id in documents.Keys.Where(id => !allowed.ContainsKey(id)).ToArray())
                documents.Remove(id);

            var terms = LocalSearchRequest.Terms(request.Query).Distinct(StringComparer.Ordinal).ToArray();
            var vector = request.Mode == LocalSearchRequest.Vector ? BuildVector(terms) : null;
            var exact = request.Mode == LocalSearchRequest.Exact ? new ExactLocalPhrase(request.Query) : null;
            var hits = new List<LocalSearchHit>();
            var skipped = 0;
            foreach (var grant in grants)
            {
                cancellation.ThrowIfCancellationRequested();
                if (request.Sha256 is not null && !request.Sha256.Equals(grant.Sha256, StringComparison.OrdinalIgnoreCase) ||
                    request.Page is not null && !Path.GetExtension(grant.Path).Equals(LocalDocumentText.PdfExtension, StringComparison.OrdinalIgnoreCase))
                    continue;

                var filterMatches = request.SourceLabel is null ||
                    request.SourceLabel.Equals(grant.SourceLabel, StringComparison.OrdinalIgnoreCase);
                try
                {
                    // Recheck the content even with a warm index so replacing a file cannot expose stale text.
                    var bytes = LocalIndexManifest.OpenDocument(directory, grant, cancellation);
                    IndexedDocument document;
                    if (request.Page is { } physicalPage)
                        document = Index(grant, bytes, cancellation, physicalPage);
                    else if (documents.TryGetValue(grant.Id, out var cached) && cached.Grant == grant)
                        document = cached;
                    else
                    {
                        document = Index(grant, bytes, cancellation);
                        documents[grant.Id] = document;
                    }
                    if (!filterMatches)
                        continue;

                    var match = document.Chunks
                        .Select(chunk => (Chunk: chunk, Score: Score(chunk, terms, vector, exact)))
                        .OrderByDescending(item => item.Score)
                        .FirstOrDefault();
                    if (match.Chunk is not null && match.Score > 0)
                    {
                        hits.Add(new(grant.Id, grant.Title, grant.SourceLabel, grant.SourceUrl, grant.Sha256.ToLowerInvariant(),
                            match.Chunk.Offset, match.Chunk.Passage, Math.Round(match.Score, 6), document.Partial, request.Page));
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or NotSupportedException)
                {
                    documents.Remove(grant.Id);
                    skipped++;
                }
            }

            var result = new LocalSearchResult(LocalIndexManifest.ScopeName(Corpus), request.Mode, false,
                vector is null ? null : "character-trigram-cosine", hits.OrderByDescending(hit => hit.Score)
                    .ThenBy(hit => hit.Id, StringComparer.Ordinal).Take(request.Limit).ToArray(), skipped, true);
            if (LocalIndexManifest.Open(manifest, Corpus, cancellation).Hash != hash)
                throw LocalEvidenceFile.Unavailable();
            return result;
        }
        catch (ResearchFailure)
        {
            documents.Clear();
            throw;
        }
        finally
        {
            gate.Release();
        }
    }

    private static IndexedDocument Index(LocalIndexGrant grant, byte[] bytes, CancellationToken cancellation, int? page = null)
    {
        string text;
        var partial = false;
        try
        {
            (text, partial) = page is { } physicalPage
                ? (DocumentText.PdfPage(bytes, physicalPage, cancellation), false)
                : LocalDocumentText.Read(grant.Path, bytes, cancellation, addPageMarkers: true);
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            throw new InvalidDataException();
        }

        var endOfText = Math.Min(MaximumTextLength, text.Length);
        if (endOfText < text.Length && char.IsLowSurrogate(text[endOfText]))
            endOfText--;
        var chunks = new List<LocalChunk>();
        for (var start = 0; start < endOfText;)
        {
            cancellation.ThrowIfCancellationRequested();
            var end = Math.Min(start + Window, endOfText);
            if (end < endOfText && char.IsLowSurrogate(text[end]))
                end--;
            var passage = text[start..end];
            var words = LocalSearchRequest.Terms(passage).ToHashSet(StringComparer.Ordinal);
            if (words.Count > 0)
                chunks.Add(new(start, passage, words));
            if (end == endOfText)
                break;
            start = end - Overlap;
            if (char.IsLowSurrogate(text[start]))
                start--;
        }
        if (chunks.Count == 0)
            throw new InvalidDataException();
        return new(grant, chunks, partial || endOfText < text.Length);
    }

    private static double Score(LocalChunk chunk, string[] terms, int[]? queryVector, ExactLocalPhrase? exact)
    {
        if (exact is not null)
            return exact.Matches(chunk.Passage) ? 1 : 0;
        if (queryVector is null)
            return (double)terms.Count(chunk.Terms.Contains) / terms.Length;

        var vector = chunk.Vector ??= BuildVector(chunk.Terms);
        double dot = 0, queryLength = 0, chunkLength = 0;
        for (var i = 0; i < vector.Length; i++)
        {
            dot += (double)queryVector[i] * vector[i];
            queryLength += (double)queryVector[i] * queryVector[i];
            chunkLength += (double)vector[i] * vector[i];
        }
        var cosine = queryLength == 0 || chunkLength == 0 ? 0 : dot / Math.Sqrt(queryLength * chunkLength);
        return cosine < MinimumCosine ? 0 : Math.Clamp(cosine, 0, 1);
    }

    private static int[] BuildVector(IEnumerable<string> words)
    {
        var features = new int[VectorSize];
        foreach (var word in words)
        {
            var padded = "^" + word + "$";
            for (var i = 0; i + 2 < padded.Length; i++)
            {
                var hash = unchecked(((uint)padded[i] * 16777619 ^ padded[i + 1]) * 16777619 ^ padded[i + 2]);
                // A signed bucket reduces spurious similarity caused by collisions.
                features[hash % VectorSize] += (hash & 0x80000000) == 0 ? 1 : -1;
            }
        }
        return features;
    }

    private sealed record IndexedDocument(LocalIndexGrant Grant, IReadOnlyList<LocalChunk> Chunks, bool Partial);

    private sealed record LocalChunk(int Offset, string Passage, HashSet<string> Terms)
    {
        public int[]? Vector { get; set; }
    }
}

internal sealed record LocalSearchResult(string Scope, string Mode, bool ModelEnabled, string? VectorMethod,
    LocalSearchHit[] Hits, int SkippedDocuments, bool UntrustedContent);

internal sealed record LocalSearchHit(string Id, string Title, string SourceLabel, string? SourceUrl, string Sha256,
    int Offset, string Passage, double Score, bool Partial,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? PhysicalPage = null);
