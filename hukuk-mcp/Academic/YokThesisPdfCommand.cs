using System.Security.Cryptography;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class YokThesisPdfCommand
{
    internal const string Command = "yok-thesis-pdf-download";
    private const string StateDirectory = "--state-directory";
    private const string ApprovedThesis = "--approve-thesis";
    private const string ApprovedDestination = "--approve-save";
    private const string Proof = "yok-author-permitted-pdf";

    internal static async Task<int> Run(string[] args, HttpClient http, TimeProvider clock, TextWriter output, TextWriter errors)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            if (args is not [Command, StateDirectory, var state, ApprovedThesis, var number, ApprovedDestination, var target] ||
                !IsRegularLocalAddress(state) || !IsRegularLocalAddress(target) ||
                !Path.GetExtension(target).Equals(LocalDocumentText.PdfExtension, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(target) is not { Length: >= 5 and <= 120 } filename ||
                filename.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                target.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "." or "..") ||
                !YokThesisSearchClient.IsThesisNumber(number))
                throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.YokThesisPdfArguments));
            state = Path.GetFullPath(state);
            target = Path.GetFullPath(target);
            LocalEvidenceFile.RequireRegularDirectory(state);
            LocalEvidenceFile.RequireRegularDirectory(Path.GetDirectoryName(target)!);
            EnsureUnused(target);

            var transport = new OfficialTransport(http, new RequestBudget(state, clock), clock, new PublicNetworkJournal(state));
            var (bytes, pages) = await new YokThesisSearchClient(transport, clock).Download(number, deadline.Token);
            Save(bytes, target, deadline.Token);
            output.WriteLine(JsonSerializer.Serialize(new
            {
                proof = Proof, thesisNumber = number, pages, bytes = bytes.Length,
                sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes))
            }, LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure failure)
        {
            return WriteError(failure.Code, failure.Message, failure.RetryAt);
        }
        catch (OperationCanceledException)
        {
            return WriteError("timeout", ResearchMessages.Get(ResearchMessages.SourceTimeout));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return WriteError("save-failed", ResearchMessages.Get(ResearchMessages.YokThesisPdfSave));
        }

        int WriteError(string code, string message, DateTimeOffset? retryAt = null)
        {
            errors.WriteLine(JsonSerializer.Serialize(new { code, message, retryAt }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    private static bool IsRegularLocalAddress(string path) => LocalEvidenceFile.IsLocalPath(path) &&
        (!OperatingSystem.IsWindows() || !path.AsSpan(3).Contains(':'));

    private static void EnsureUnused(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
            throw new ResearchFailure("target-exists", ResearchMessages.Get(ResearchMessages.YokThesisPdfTargetExists));
    }

    private static void Save(byte[] bytes, string target, CancellationToken cancellation)
    {
        var directory = Path.GetDirectoryName(target)!;
        var staged = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
        var ownsStage = false;
        try
        {
            LocalEvidenceFile.RequireRegularDirectory(directory);
            EnsureUnused(target);
            using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsStage = true;
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }
            LocalEvidenceFile.RequireRegularDirectory(directory);
            cancellation.ThrowIfCancellationRequested();
            File.Move(staged, target, overwrite: false);
            ownsStage = false;
        }
        catch (IOException) when (File.Exists(target) || Directory.Exists(target))
        {
            EnsureUnused(target);
            throw;
        }
        finally
        {
            if (ownsStage)
            {
                try { File.Delete(staged); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
