using System.Security.Cryptography;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record VaultOcrApproval(string EnginePath, string EngineSha256, string TurkishModelPath, string TurkishModelSha256)
{
    internal const string Option = "--private-vault-ocr";
    private const int MaximumApprovalBytes = 4096;
    private const int MaximumRuntimeFileBytes = 32 * 1024 * 1024;

    internal static VaultOcrApproval Read(string path)
    {
        try
        {
            var bytes = LocalEvidenceFile.ReadFile(path, MaximumApprovalBytes, CancellationToken.None);
            var value = JsonSerializer.Deserialize<VaultOcrApproval>(LocalEvidenceFile.JsonBytes(bytes), LocalSearchRequest.Wire);
            if (!OperatingSystem.IsWindows() || value is null ||
                !ValidFile(value.EnginePath, "tesseract.exe") ||
                !ValidFile(value.TurkishModelPath, "tur.traineddata") ||
                !LocalEvidenceFile.IsLowerSha256(value.EngineSha256) || !LocalEvidenceFile.IsLowerSha256(value.TurkishModelSha256))
                throw new IOException();
            using var engine = OpenVerified(value.EnginePath, value.EngineSha256, CancellationToken.None);
            using var model = OpenVerified(value.TurkishModelPath, value.TurkishModelSha256, CancellationToken.None);
            return value;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            throw PrivateVault.Fail("local-ocr-unavailable", ResearchMessages.VaultOcrUnavailable);
        }
    }

    internal static FileStream OpenVerified(string path, string approvedHash, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        LocalEvidenceFile.RequireRegularPath(path);
        var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (input.Length is <= 0 or > MaximumRuntimeFileBytes ||
                Convert.ToHexStringLower(SHA256.HashData(input)) != approvedHash)
                throw new IOException();
            LocalEvidenceFile.RequireRegularPath(path);
            cancellation.ThrowIfCancellationRequested();
            // Keep the verified file open while the engine consumes it.
            return input;
        }
        catch
        {
            input.Dispose();
            throw;
        }
    }

    private static bool ValidFile(string? path, string expected) =>
        path is not null && LocalEvidenceFile.IsLocalPath(path) &&
        Path.GetFileName(path).Equals(expected, StringComparison.OrdinalIgnoreCase);
}
