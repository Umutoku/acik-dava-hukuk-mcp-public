using System.Security.Cryptography;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class PrivateVault(string path, string password)
{
    internal const string PasswordVariable = "ACIK_DAVA_VAULT_PASSWORD";
    internal const string Extension = ".advault";
    internal const int MaximumDocuments = 32;
    internal const int MaximumCases = 32;
    internal const int MaximumSourceBytes = 16 * 1024 * 1024;
    private const int MaximumVaultBytes = 24 * 1024 * 1024;
    private const int SelectionLimit = 64 * 1024;
    private readonly VaultEncryption encryption = new(password);

    internal (string VaultId, string VaultRevision) Save(string selectionPath, string? expectedRevision, CancellationToken cancellation)
    {
        string? staging = null;
        try
        {
            var parent = Path.GetDirectoryName(path)!;
            LocalEvidenceFile.RequireRegularDirectory(parent);
            var lockPath = path + ".lock";
            if (Exists(lockPath))
                LocalEvidenceFile.RequireRegularPath(lockPath);
            using var gate = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            if (expectedRevision is null && Exists(path))
                throw Fail("vault-exists", ResearchMessages.VaultExists);
            var id = Guid.NewGuid().ToString("N");
            if (expectedRevision is not null)
            {
                using var previous = Open(expectedRevision, cancellation);
                id = previous.Archive.Id;
            }
            using var archive = Import(id, selectionPath, cancellation);
            var encrypted = encryption.Encrypt(archive);
            var revision = Hash(encrypted);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                staging = temporary;
                file.Write(encrypted);
                file.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            LocalEvidenceFile.RequireRegularDirectory(parent);
            if (expectedRevision is not null)
                RequireRevision(expectedRevision, cancellation);
            File.Move(temporary, path, overwrite: expectedRevision is not null);
            staging = null;
            return (id, revision);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException or JsonException or ArgumentException)
        {
            throw Fail("vault-unavailable", ResearchMessages.VaultUnavailable);
        }
        finally
        {
            if (staging is not null)
            {
                try { File.Delete(staging); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    internal VaultOpen Open(string? revision, CancellationToken cancellation, bool quoteApprovalKey = false)
    {
        try
        {
            var encrypted = LocalEvidenceFile.ReadFile(path, MaximumVaultBytes, cancellation, allowReplaceWhileReading: true);
            var actual = Hash(encrypted);
            if (revision is not null && actual != revision)
                throw Fail("vault-revision-changed", ResearchMessages.VaultRevisionChanged);
            var archive = encryption.Decrypt(encrypted, quoteApprovalKey, out var signingKey);
            return new(archive, actual, signingKey);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException or JsonException or ArgumentException)
        {
            throw Fail("vault-unavailable", ResearchMessages.VaultUnavailable);
        }
    }

    internal void RequireRevision(string expected, CancellationToken cancellation)
    {
        try
        {
            if (Hash(LocalEvidenceFile.ReadFile(path, MaximumVaultBytes, cancellation, allowReplaceWhileReading: true)) != expected)
                throw Fail("vault-revision-changed", ResearchMessages.VaultRevisionChanged);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw Fail("vault-unavailable", ResearchMessages.VaultUnavailable);
        }
    }

    private static VaultArchive Import(string id, string selectionPath, CancellationToken cancellation)
    {
        var selection = JsonSerializer.Deserialize<VaultSelection>(
            LocalEvidenceFile.JsonBytes(LocalEvidenceFile.ReadFile(selectionPath, SelectionLimit, cancellation)), LocalSearchRequest.Wire);
        if (selection?.Cases is not { Length: >= 1 and <= MaximumCases })
            throw Fail("invalid-selection", ResearchMessages.VaultSelectionInvalid);
        var caseIds = new HashSet<string>(StringComparer.Ordinal);
        var documentIds = new HashSet<string>(StringComparer.Ordinal);
        var cases = new List<VaultCase>();
        var importedBytes = new List<byte[]>();
        var total = 0;
        try
        {
            foreach (var selected in selection.Cases)
            {
                if (selected is null || !PetitionPair.Id(selected.Id) || !caseIds.Add(selected.Id) ||
                    !LocalSearchRequest.SafeText(selected.Title, 160) || selected.Folder is null ||
                    !LocalEvidenceFile.IsLocalPath(selected.Folder) || selected.Documents is not { Length: <= MaximumDocuments })
                    throw Fail("invalid-selection", ResearchMessages.VaultSelectionInvalid);
                var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(selected.Folder));
                LocalEvidenceFile.RequireRegularDirectory(folder);
                var docs = new List<VaultDocument>();
                foreach (var doc in selected.Documents)
                {
                    if (doc is null || !PetitionPair.Id(doc.Id) || !documentIds.Add(doc.Id) || documentIds.Count > MaximumDocuments)
                        throw Fail("invalid-selection", ResearchMessages.VaultSelectionInvalid);
                    var grant = new LocalIndexGrant(doc.Id, doc.Path, doc.Title, "vault", doc.Sha256, null);
                    if (!LocalIndexManifest.Valid(grant, LocalCorpus.Private))
                        throw Fail("invalid-selection", ResearchMessages.VaultSelectionInvalid);
                    byte[] bytes = LocalIndexManifest.OpenDocument(folder, grant, cancellation);
                    importedBytes.Add(bytes);
                    total += bytes.Length;
                    if (total > MaximumSourceBytes)
                        throw Fail("invalid-selection", ResearchMessages.VaultSelectionInvalid);
                    docs.Add(new(doc.Id, doc.Title, Path.GetExtension(doc.Path).ToLowerInvariant(), doc.Sha256.ToLowerInvariant(), bytes));
                }
                cases.Add(new(selected.Id, selected.Title, docs.ToArray()));
            }
            return new(id, cases.ToArray());
        }
        catch
        {
            foreach (var bytes in importedBytes) CryptographicOperations.ZeroMemory(bytes);
            throw;
        }
    }

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static bool Exists(string fullPath)
    {
        try { _ = File.GetAttributes(fullPath); return true; }
        catch (FileNotFoundException) { return false; }
    }

    internal static ResearchFailure Fail(string code, string message) => new(code, ResearchMessages.Get(message));
}

internal sealed record VaultSelection(VaultSelectedCase[] Cases);
internal sealed record VaultSelectedCase(string Id, string Title, string Folder, VaultSelectedDocument[] Documents);
internal sealed record VaultSelectedDocument(string Id, string Title, string Path, string Sha256);
internal sealed record VaultDocument(string Id, string Name, string Extension, string Sha256, byte[] Content);
internal sealed record VaultCase(string Id, string Title, VaultDocument[] Documents);

internal sealed record VaultArchive(string Id, VaultCase[] Cases) : IDisposable
{
    internal bool Valid()
    {
        if (!PetitionPair.Id(Id) || Cases is not { Length: >= 1 and <= PrivateVault.MaximumCases })
            return false;
        var caseIds = new HashSet<string>(StringComparer.Ordinal);
        var docIds = new HashSet<string>(StringComparer.Ordinal);
        var total = 0L;
        foreach (var item in Cases)
        {
            if (item is null || !PetitionPair.Id(item.Id) || !caseIds.Add(item.Id) ||
                !LocalSearchRequest.SafeText(item.Title, 160) || item.Documents is null)
                return false;
            foreach (var doc in item.Documents)
            {
                if (doc is null || !PetitionPair.Id(doc.Id) || !docIds.Add(doc.Id) || docIds.Count > PrivateVault.MaximumDocuments ||
                    !LocalSearchRequest.SafeText(doc.Name, 160) || !LocalEvidenceFile.IsLowerSha256(doc.Sha256) ||
                    doc.Extension is not (".txt" or ".md" or LocalDocumentText.PdfExtension or LocalDocumentText.WordExtension) ||
                    doc.Content is not { Length: > 0 and <= LocalEvidenceFile.MaxDocumentBytes })
                    return false;
                total += doc.Content.Length;
                if (total > PrivateVault.MaximumSourceBytes)
                    return false;
            }
        }
        return true;
    }

    public void Dispose()
    {
        foreach (var item in Cases ?? [])
            foreach (var doc in item?.Documents ?? [])
                if (doc?.Content is { } bytes) CryptographicOperations.ZeroMemory(bytes);
    }
}

internal sealed record VaultOpen(VaultArchive Archive, string Revision, byte[]? QuoteApprovalKey) : IDisposable
{
    public void Dispose()
    {
        Archive.Dispose();
        if (QuoteApprovalKey is not null) CryptographicOperations.ZeroMemory(QuoteApprovalKey);
    }
}
