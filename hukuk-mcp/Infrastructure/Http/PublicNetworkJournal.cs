using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed class PublicNetworkJournal(string stateDirectory)
{
    internal const string DirectoryName = "network-journal";
    internal const string UnavailableCode = "journal-unavailable";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    internal enum Outcome { Started, Succeeded, Failed, RateLimited, Blocked, TimedOut, Cancelled }
    internal enum Verb { Get, Post, Other }

    internal Attempt Begin(Uri? address, HttpMethod method, DateTimeOffset timestampUtc)
    {
        OfficialBudgetHosts.Resolve(address);
        var entry = new Entry(timestampUtc, address!.IdnHost, Method(method), Outcome.Started, null);
        try
        {
            var directory = Path.Combine(stateDirectory, DirectoryName);
            LocalEvidenceFile.RequireRegularDirectory(stateDirectory);
            Directory.CreateDirectory(directory);
            LocalEvidenceFile.RequireRegularDirectory(directory);
            var attempt = new Attempt(Path.Combine(directory, Guid.NewGuid().ToString("N") + ".json"), entry);
            attempt.Write(entry, overwrite: false);
            return attempt;
        }
        catch (Exception error) when (IsFileAccessError(error))
        {
            throw new ResearchFailure(UnavailableCode, ResearchMessages.Get(ResearchMessages.NetworkJournalUnavailable));
        }
    }

    private static Verb Method(HttpMethod method) => method == HttpMethod.Get ? Verb.Get :
        method == HttpMethod.Post ? Verb.Post : Verb.Other;

    private static bool IsFileAccessError(Exception error) => error is IOException or UnauthorizedAccessException;

    internal sealed record Entry(DateTimeOffset TimestampUtc, string Host, Verb Method, Outcome Outcome, int? HttpStatus);

    internal sealed class Attempt(string destination, Entry started)
    {
        internal void Complete(Outcome outcome, int? httpStatus)
        {
            try
            {
                Write(started with { Outcome = outcome, HttpStatus = httpStatus }, overwrite: true);
            }
            catch (Exception error) when (IsFileAccessError(error))
            {
                // The durable started record remains available when the outcome cannot be written.
            }
        }

        internal void Write(Entry entry, bool overwrite)
        {
            LocalEvidenceFile.RequireRegularDirectory(Path.GetDirectoryName(destination)!);
            var pending = Path.ChangeExtension(destination, ".tmp");
            var created = false;
            try
            {
                using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    JsonSerializer.Serialize(stream, entry, JsonOptions);
                    stream.Flush(flushToDisk: true);
                }
                File.Move(pending, destination, overwrite);
                created = false;
            }
            finally
            {
                if (created)
                {
                    try { File.Delete(pending); }
                    catch (Exception error) when (IsFileAccessError(error)) { }
                }
            }
        }
    }
}
