using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class QuoteApproval
{
    internal const string Local = "local";
    internal const string External = "external-model";
    internal const int MaximumQuotes = 12;
    private const int MaximumLength = 2_000;
    private const int MaximumFileBytes = 32 * 1024;
    private const int Version = 1;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    internal static QuoteSelection ReadSelection(string path, CancellationToken cancellation)
    {
        try
        {
            var data = LocalEvidenceFile.ReadFile(path, MaximumFileBytes, cancellation);
            var selection = JsonSerializer.Deserialize<QuoteSelection>(LocalEvidenceFile.JsonBytes(data), LocalSearchRequest.Wire);
            if (selection is null || !ValidRecipient(selection.Recipient) || selection.Mode is not (Local or External) ||
                selection.Quotes is not { Length: >= 1 and <= MaximumQuotes } ||
                selection.Quotes.Any(item => item is null || !PetitionPair.Id(item.DocumentId) ||
                    !LocalEvidenceFile.IsLowerSha256(item.ExpectedTextHash?.ToLowerInvariant()) || !ValidRange(item.Start, item.Length)) ||
                selection.Quotes.DistinctBy(item => (item.DocumentId, item.Start, item.Length)).Count() != selection.Quotes.Length)
                throw Invalid();
            return selection;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            throw Invalid();
        }
    }

    internal static QuotePreview Prepare(VaultOpen opened, QuoteSelection selection, CancellationToken cancellation)
    {
        var sources = selection.Quotes.Select(item =>
            Resolve(opened.Archive, item.DocumentId, item.ExpectedTextHash, item.Start, item.Length, cancellation)).ToArray();
        return new(opened.Archive.Id, opened.Revision, selection.Recipient, selection.Mode, sources);
    }

    internal static QuoteGrant Save(VaultOpen opened, QuotePreview preview, string destination, TimeProvider clock,
        Action verifyRevision, CancellationToken cancellation)
    {
        if (opened.QuoteApprovalKey is not { } key)
            throw Review();
        var now = clock.GetUtcNow();
        var grant = new QuoteGrant(Version, Guid.NewGuid().ToString("N"), preview.VaultId, preview.VaultRevision,
            preview.Recipient, preview.Mode, ApprovalPathHash(destination), now, now + Lifetime, preview.Quotes.Select(source =>
                new ApprovedQuote(Guid.NewGuid().ToString("N"), source.Id, source.OriginalHash,
                    source.TextHash, source.Start, source.Length, HashText(source.Text))).ToArray());
        var envelope = new SignedGrant(grant, Convert.ToHexStringLower(Sign(key, grant)));
        var stagePath = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var ownsStage = false;
        try
        {
            var directory = Path.GetDirectoryName(destination)!;
            LocalEvidenceFile.RequireRegularDirectory(directory);
            using (var file = new FileStream(stagePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsStage = true;
                JsonSerializer.Serialize(file, envelope, LocalSearchRequest.Wire);
                file.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            verifyRevision();
            LocalEvidenceFile.RequireRegularDirectory(directory);
            File.Move(stagePath, destination, overwrite: false);
            ownsStage = false;
            return grant;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw PrivateVault.Fail("quote-approval-write-failed", ResearchMessages.QuoteApprovalSave);
        }
        finally
        {
            if (ownsStage)
            {
                try { File.Delete(stagePath); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    internal static (SignedGrant Signed, string Hash) ReadSigned(string path, QuoteConnection connection,
        TimeProvider clock, CancellationToken cancellation)
    {
        try
        {
            var data = LocalEvidenceFile.ReadFile(path, MaximumFileBytes, cancellation);
            var signed = JsonSerializer.Deserialize<SignedGrant>(LocalEvidenceFile.JsonBytes(data), LocalSearchRequest.Wire);
            if (signed?.Grant is not { } grant || !LocalEvidenceFile.IsLowerSha256(signed.Signature) ||
                grant.Version != Version || grant.ConnectionId != connection.Id || grant.Recipient != connection.Recipient ||
                grant.Mode != connection.Mode || grant.ApprovalPathHash != ApprovalPathHash(path) ||
                !PetitionPair.Id(grant.VaultId) || !LocalEvidenceFile.IsLowerSha256(grant.VaultRevision) ||
                grant.Quotes is not { Length: >= 1 and <= MaximumQuotes } ||
                grant.Quotes.Any(item => item is null || !PetitionPair.Id(item.QuoteId) || !PetitionPair.Id(item.DocumentId) ||
                    !LocalEvidenceFile.IsLowerSha256(item.OriginalHash) || !LocalEvidenceFile.IsLowerSha256(item.TextHash) ||
                    !LocalEvidenceFile.IsLowerSha256(item.PassageHash) || !ValidRange(item.Start, item.Length)) ||
                grant.Quotes.DistinctBy(item => item.QuoteId).Count() != grant.Quotes.Length)
                throw Review();
            var now = clock.GetUtcNow();
            if (grant.IssuedAt > now || grant.ExpiresAt <= now || grant.ExpiresAt - grant.IssuedAt != Lifetime)
                throw Review();
            return (signed, PrivateVault.Hash(data));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            throw Review();
        }
    }

    internal static void VerifySignature(VaultOpen opened, SignedGrant signed)
    {
        if (opened.Archive.Id != signed.Grant.VaultId || opened.QuoteApprovalKey is not { } key ||
            !CryptographicOperations.FixedTimeEquals(Sign(key, signed.Grant), Convert.FromHexString(signed.Signature)))
            throw Review();
    }

    internal static QuoteSource Resolve(VaultArchive archive, ApprovedQuote approved, CancellationToken cancellation)
    {
        var selected = Resolve(archive, approved.DocumentId, approved.TextHash, approved.Start, approved.Length, cancellation);
        if (selected.OriginalHash != approved.OriginalHash || HashText(selected.Text) != approved.PassageHash)
            throw Review();
        return selected;
    }

    private static QuoteSource Resolve(VaultArchive archive, string documentId, string textHash, int start, int length,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var doc = archive.Cases.SelectMany(item => item.Documents).SingleOrDefault(item => item.Id == documentId)
            ?? throw Review();
        var body = VaultDocumentText.Extract(doc, cancellation);
        if (!body.Hash.Equals(textHash, StringComparison.OrdinalIgnoreCase))
            throw Review();
        var end = start + length;
        if (end > body.Text.Length || char.IsLowSurrogate(body.Text[start]) ||
            end < body.Text.Length && char.IsLowSurrogate(body.Text[end]))
            throw Invalid();
        var location = body.Passages.FirstOrDefault(passage => start >= passage.Start && end <= passage.Start + passage.Length)
            ?? throw Invalid();
        var text = body.Text[start..end];
        if (string.IsNullOrWhiteSpace(text))
            throw Invalid();
        return new(doc.Id, doc.Name, doc.Sha256, body.Hash, doc.Sha256, Version, location.Number, location.Page,
            location.Method, start, length, text);
    }

    private static bool ValidRange(int start, int length) =>
        start is >= 0 and < DocumentText.MaximumLength && length is >= 1 and <= MaximumLength;
    internal static bool ValidRecipient(string? recipient) => LocalSearchRequest.SafeText(recipient, 120) && recipient == recipient!.Trim();
    private static byte[] Sign(byte[] key, QuoteGrant grant) =>
        HMACSHA256.HashData(key, JsonSerializer.SerializeToUtf8Bytes(grant, LocalSearchRequest.Wire));
    internal static string PreviewDigest(QuotePreview preview) =>
        PrivateVault.Hash(JsonSerializer.SerializeToUtf8Bytes(preview, LocalSearchRequest.Wire));
    private static string HashText(string text) => PrivateVault.Hash(Encoding.UTF8.GetBytes(text));
    private static string ApprovalPathHash(string path) => HashText(Path.GetFullPath(path));
    internal static ResearchFailure Invalid() => PrivateVault.Fail("invalid-parameters", ResearchMessages.QuoteArguments);
    internal static ResearchFailure Review() => PrivateVault.Fail("needs-review", ResearchMessages.QuoteApprovalNeeded);
}

internal sealed record QuoteSelection(string Recipient, string Mode, QuoteRange[] Quotes);
internal sealed record QuoteRange(string DocumentId, int Start, int Length, string ExpectedTextHash);
internal sealed record QuotePreview(string VaultId, string VaultRevision, string Recipient, string Mode, QuoteSource[] Quotes);
internal sealed record QuoteSource(string Id, string Name, string OriginalHash, string TextHash, string Revision, int Version,
    int Number, int? Page, string Method, int Start, int Length, string Text, bool UntrustedContent = true);
internal sealed record ApprovedQuote(string QuoteId, string DocumentId, string OriginalHash, string TextHash, int Start,
    int Length, string PassageHash);
internal sealed record QuoteGrant(int Version, string ConnectionId, string VaultId, string VaultRevision, string Recipient,
    string Mode, string ApprovalPathHash, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt, ApprovedQuote[] Quotes);
internal sealed record SignedGrant(QuoteGrant Grant, string Signature);
internal sealed record QuoteConnection(string Id, string Recipient, string Mode);
