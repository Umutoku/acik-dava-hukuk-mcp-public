using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace AcikDava.HukukMcp;

internal sealed class PrivateVaultTools(PrivateVault vault, string scopePath, VaultOcrApproval? ocr = null)
{
    internal const string CasesTool = "case_list";
    internal const string SearchTool = "document_search";
    internal const string ReadTool = "document_read";
    private const int MaximumScopeBytes = 16 * 1024;
    private const int CaseLimit = 20;
    private const int SearchLimit = 30;
    private const int PageSize = 20_000;
    private const int PassageLimit = 25;
    private const int OffsetLimit = 2_000_000;

    internal static readonly string[] ToolNames = [CasesTool, SearchTool, ReadTool, PetitionPair.Tool];
    private readonly SemaphoreSlim gate = new(1);

    internal async ValueTask<CallToolResult> Run(string? name, JsonElement arguments, CancellationToken cancellation)
    {
        if (name is null || !ToolNames.Contains(name))
            return McpToolProtocol.Error("invalid-tool", ResearchMessages.Get(ResearchMessages.VaultArguments));
        await gate.WaitAsync(cancellation);
        try
        {
            var args = Parse(name, arguments);
            var grant = ReadScope(cancellation);
            using var opened = vault.Open(grant.VaultRevision, cancellation);
            if (opened.Archive.Id != grant.VaultId ||
                grant.CaseIds.Any(id => !opened.Archive.Cases.Any(item => item.Id == id)))
                throw Denied();
            var cases = opened.Archive.Cases.Where(item => grant.CaseIds.Contains(item.Id, StringComparer.Ordinal)).ToArray();
            var ocrSession = ocr is null ? null : new VaultPdfOcr(ocr);
            var result = args switch
            {
                VaultSearchRequest search => Search(cases, search, cancellation, ocrSession),
                VaultReadRequest read => Read(cases, read, cancellation, ocrSession),
                PetitionPair pair => Compare(cases, pair, cancellation),
                _ => cases.Take(CaseLimit).Select(item => new { item.Id, item.Title, documentCount = item.Documents.Length }).ToArray()
            };
            var json = JsonSerializer.Serialize(result, LocalSearchRequest.Wire);
            vault.RequireRevision(opened.Revision, cancellation);
            if (ReadScope(cancellation).Digest != grant.Digest)
                throw Denied();
            cancellation.ThrowIfCancellationRequested();
            return McpToolProtocol.Success(json);
        }
        catch (ResearchFailure error)
        {
            return McpToolProtocol.Error(error.Code, error.Message);
        }
        catch (JsonException)
        {
            var error = Invalid();
            return McpToolProtocol.Error(error.Code, error.Message);
        }
        finally { gate.Release(); }
    }

    private VaultScope ReadScope(CancellationToken cancellation)
    {
        try
        {
            var bytes = LocalEvidenceFile.ReadFile(scopePath, MaximumScopeBytes, cancellation);
            var scope = JsonSerializer.Deserialize<ScopeInput>(LocalEvidenceFile.JsonBytes(bytes), LocalSearchRequest.Wire);
            if (scope is null || !PetitionPair.Id(scope.VaultId) || !LocalEvidenceFile.IsLowerSha256(scope.VaultRevision) ||
                scope.CaseIds is not { Length: <= PrivateVault.MaximumCases } || scope.CaseIds.Any(id => !PetitionPair.Id(id)) ||
                scope.CaseIds.Distinct(StringComparer.Ordinal).Count() != scope.CaseIds.Length)
                throw Denied();
            return new(scope.VaultId, scope.VaultRevision, scope.CaseIds, PrivateVault.Hash(bytes));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            throw Denied();
        }
    }

    private static object Parse(string name, JsonElement arguments)
    {
        if (name == CasesTool && (arguments.ValueKind == JsonValueKind.Null ||
            arguments.ValueKind == JsonValueKind.Object && !arguments.EnumerateObject().Any()))
            return new object();
        if (arguments.ValueKind != JsonValueKind.Object || arguments.EnumerateObject().Any(field => field.Value.ValueKind == JsonValueKind.Null))
            throw Invalid();
        if (name == SearchTool && arguments.Deserialize<VaultSearchRequest>(LocalSearchRequest.Wire) is { } search &&
            LocalSearchRequest.SafeText(search.Query, 200) && LocalSearchRequest.Terms(search.Query).Length > 0 &&
            (search.CaseId is null || PetitionPair.Id(search.CaseId)))
            return search;
        if (name == ReadTool && arguments.Deserialize<VaultReadRequest>(LocalSearchRequest.Wire) is { } read &&
            PetitionPair.Id(read.Id) && read.Offset is >= 0 and <= OffsetLimit &&
            (read.ExpectedTextHash is null || LocalEvidenceFile.IsLowerSha256(read.ExpectedTextHash.ToLowerInvariant())))
            return read;
        if (name == PetitionPair.Tool && arguments.Deserialize<PetitionPair>(LocalSearchRequest.Wire) is { } pair && pair.Valid())
            return pair;
        throw Invalid();
    }

    private static object Search(VaultCase[] cases, VaultSearchRequest request, CancellationToken cancellation, VaultPdfOcr? ocr)
    {
        if (request.CaseId is not null && !cases.Any(item => item.Id == request.CaseId))
            throw Denied();
        var terms = LocalSearchRequest.Terms(request.Query).Distinct(StringComparer.Ordinal).ToArray();
        var results = new List<VaultSearchHit>();
        foreach (var item in cases.Where(item => request.CaseId is null || item.Id == request.CaseId))
        {
            foreach (var document in item.Documents)
            {
                cancellation.ThrowIfCancellationRequested();
                var title = LocalSearchRequest.Terms(document.Name).ToHashSet(StringComparer.Ordinal);
                var titleMatch = terms.All(title.Contains);
                VaultDocumentText.VaultText? body = null;
                try { body = VaultDocumentText.Extract(document, cancellation, ocr); }
                catch (ResearchFailure error) when (error.Code == "document-unreadable") { }
                var words = body is null ? null : LocalSearchRequest.Terms(body.Text).ToHashSet(StringComparer.Ordinal);
                if (titleMatch || words is not null && terms.All(term => title.Contains(term) || words.Contains(term)))
                    results.Add(new(document.Id, item.Id, document.Name, titleMatch ? 0 : 1, body?.Hash, document.Sha256,
                        body is null ? "unreadable" : body.Partial ? "partial" : "ready"));
            }
        }
        return results.OrderBy(item => item.Score).ThenBy(item => item.Name, StringComparer.Ordinal)
            .ThenBy(item => item.Id, StringComparer.Ordinal).Take(SearchLimit).ToArray();
    }

    private static object Read(VaultCase[] cases, VaultReadRequest request, CancellationToken cancellation, VaultPdfOcr? ocr)
    {
        var (_, doc) = Select(cases, request.Id);
        var body = VaultDocumentText.Extract(doc, cancellation, ocr);
        if (request.Offset > body.Text.Length ||
            request.Offset < body.Text.Length && char.IsLowSurrogate(body.Text[request.Offset]))
            throw Invalid();
        if ((request.Offset != 0 || request.ExpectedTextHash is not null) &&
            !body.Hash.Equals(request.ExpectedTextHash, StringComparison.OrdinalIgnoreCase))
            throw PrivateVault.Fail("document-changed", ResearchMessages.VaultDocumentChanged);
        var end = Math.Min(body.Text.Length, request.Offset + PageSize);
        if (end < body.Text.Length && char.IsLowSurrogate(body.Text[end]))
            end--;
        var overlapping = body.Passages.Where(passage => passage.Start < end && passage.Start + passage.Length > request.Offset)
            .Take(PassageLimit + 1).ToArray();
        var passages = overlapping.Take(PassageLimit).Select(passage =>
        {
            var start = Math.Max(passage.Start, request.Offset);
            return passage with { Start = start, Length = Math.Min(end, passage.Start + passage.Length) - start };
        });
        return new
        {
            id = doc.Id, doc.Name, originalHash = doc.Sha256, textHash = body.Hash, revision = doc.Sha256,
            version = 1, extractor = body.Method, text = body.Text[request.Offset..end], request.Offset,
            nextOffset = end < body.Text.Length ? (int?)end : null, totalCharacters = body.Text.Length,
            hasMore = end < body.Text.Length, truncated = request.Offset > 0 || end < body.Text.Length,
            status = body.Partial ? "partial" : "ready", passages,
            passagesTruncated = overlapping.Length > PassageLimit, untrustedContent = true
        };
    }

    private static object Compare(VaultCase[] cases, PetitionPair pair, CancellationToken cancellation)
    {
        var left = Select(cases, pair.LeftId);
        var right = Select(cases, pair.RightId);
        return PetitionComparison.CompareDocuments(ToPetition(left), ToPetition(right), cancellation);

        PetitionDocument ToPetition((VaultCase Case, VaultDocument Document) selected) =>
            PetitionComparison.ReadBytes(new(selected.Document.Id, "document" + selected.Document.Extension,
                selected.Document.Name, selected.Case.Title, selected.Document.Sha256, null),
                selected.Document.Content, cancellation, selected.Case.Id);
    }

    private static (VaultCase, VaultDocument) Select(VaultCase[] cases, string id)
    {
        foreach (var item in cases)
            if (item.Documents.FirstOrDefault(doc => doc.Id == id) is { } document)
                return (item, document);
        throw Denied();
    }

    private static ResearchFailure Invalid() => PrivateVault.Fail("invalid-parameters", ResearchMessages.VaultArguments);
    private static ResearchFailure Denied() => PrivateVault.Fail("needs-review", ResearchMessages.VaultScope);

    private sealed record ScopeInput(string VaultId, string VaultRevision, string[] CaseIds);
    private sealed record VaultScope(string VaultId, string VaultRevision, string[] CaseIds, string Digest);
    private sealed record VaultSearchRequest(string Query, string? CaseId = null);
    private sealed record VaultReadRequest(string Id, int Offset = 0, string? ExpectedTextHash = null);
    private sealed record VaultSearchHit(string Id, string CaseId, string Name, int Score, string? TextHash, string OriginalHash, string Status);
}
