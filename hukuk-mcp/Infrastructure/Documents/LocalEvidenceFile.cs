using System.Security.Cryptography;

namespace AcikDava.HukukMcp;

internal static class LocalEvidenceFile
{
    internal const int MaxDocumentBytes = 4 * 1024 * 1024;

    internal static bool IsLocalPath(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            return false;
        if (!OperatingSystem.IsWindows())
            return true;
        var root = Path.GetPathRoot(path);
        return root is { Length: 3 } && char.IsAsciiLetter(root[0]) &&
            new DriveInfo(root).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram;
    }

    internal static byte[] ReadFile(string path, int maxBytes, CancellationToken cancellation, bool allowReplaceWhileReading = false)
    {
        RequireRegularPath(path);
        var sharing = allowReplaceWhileReading ? FileShare.Read | FileShare.Delete : FileShare.Read;
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, sharing);
        if (input.Length is <= 0 || input.Length > maxBytes)
            throw new IOException();

        var bytes = new byte[input.Length];
        for (var position = 0; position < bytes.Length;)
        {
            cancellation.ThrowIfCancellationRequested();
            var count = input.Read(bytes, position, Math.Min(32 * 1024, bytes.Length - position));
            if (count == 0)
                throw new IOException();
            position += count;
        }
        if (input.ReadByte() != -1)
            throw new IOException();
        RequireRegularPath(path);
        return bytes;
    }

    internal static void RequireRegularPath(string path)
    {
        var file = File.GetAttributes(path);
        if ((file & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
            throw new IOException();

        RequireRegularDirectory(Path.GetDirectoryName(path)!);
    }

    internal static void RequireRegularDirectory(string path)
    {
        for (var parent = path; parent is not null; parent = Path.GetDirectoryName(parent))
        {
            var directory = File.GetAttributes(parent);
            if ((directory & FileAttributes.Directory) == 0 || (directory & FileAttributes.ReparsePoint) != 0)
                throw new IOException();
        }
    }

    internal static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static bool IsLowerSha256(string? value) =>
        value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    internal static ReadOnlySpan<byte> JsonBytes(byte[] bytes) =>
        bytes.AsSpan().StartsWith("\uFEFF"u8) ? bytes.AsSpan(3) : bytes;

    internal static ResearchFailure Unavailable() =>
        new("local-approval-unavailable", ResearchMessages.Get(ResearchMessages.LocalIndexApproval));
}
