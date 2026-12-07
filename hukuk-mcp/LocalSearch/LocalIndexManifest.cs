using System.Text.Json;

namespace AcikDava.HukukMcp;

internal enum LocalCorpus
{
    Public,
    Private
}

internal sealed record LocalIndexGrant(string Id, string Path, string Title, string SourceLabel, string Sha256, string? SourceUrl);

internal sealed record LocalIndexManifest(string Scope, LocalIndexGrant[] Documents)
{
    private const int MaximumManifestBytes = 64 * 1024;
    private const int MaximumDocuments = 32;

    internal static string ScopeName(LocalCorpus corpus) => corpus == LocalCorpus.Public ? "public" : "private";

    internal static (LocalIndexGrant[] Grants, string Hash) Open(string manifest, LocalCorpus corpus, CancellationToken cancellation)
    {
        try
        {
            var bytes = LocalEvidenceFile.ReadFile(manifest, MaximumManifestBytes, cancellation);
            var data = JsonSerializer.Deserialize<LocalIndexManifest>(bytes, LocalSearchRequest.Wire);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (data?.Scope != ScopeName(corpus) || data.Documents is not { Length: <= MaximumDocuments } ||
                data.Documents.Any(grant => !Valid(grant, corpus) || !ids.Add(grant.Id)))
                throw LocalEvidenceFile.Unavailable();
            return (data.Documents, LocalEvidenceFile.Sha256(bytes));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    internal static byte[] OpenDocument(string directory, LocalIndexGrant grant, CancellationToken cancellation)
    {
        var path = Path.GetFullPath(grant.Path, directory);
        var relative = Path.GetRelativePath(directory, path);
        if (Path.IsPathRooted(relative) || relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0] is ".." or ".")
            throw new IOException();
        var bytes = LocalEvidenceFile.ReadFile(path, LocalEvidenceFile.MaxDocumentBytes, cancellation);
        if (!LocalEvidenceFile.Sha256(bytes).Equals(grant.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new IOException();
        return bytes;
    }

    internal static bool Valid(LocalIndexGrant? grant, LocalCorpus corpus)
    {
        if (grant is null || grant.Id is not { Length: >= 1 and <= 64 } ||
            !grant.Id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_') ||
            !LocalSearchRequest.SafeText(grant.Path, 240) ||
            !LocalSearchRequest.SafeText(grant.Title, 160) || !LocalSearchRequest.SafeText(grant.SourceLabel, 80) ||
            grant.Sha256 is not { Length: 64 } || !grant.Sha256.All(char.IsAsciiHexDigit))
            return false;
        var segments = grant.Path.Split('/', '\\');
        return !Path.IsPathRooted(grant.Path) &&
            segments.All(segment => segment.Length > 0 && segment is not ("." or "..") &&
                !segment.EndsWith('.') && !segment.EndsWith(' ') &&
                segment.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) < 0) &&
            Path.GetExtension(grant.Path).ToLowerInvariant() is ".txt" or ".md" or LocalDocumentText.PdfExtension or LocalDocumentText.WordExtension &&
            (grant.SourceUrl is null || corpus == LocalCorpus.Public && grant.SourceUrl.Length <= 512 &&
                Uri.TryCreate(grant.SourceUrl, UriKind.Absolute, out var url) &&
                url.Scheme == Uri.UriSchemeHttps && url.UserInfo.Length == 0);
    }
}
