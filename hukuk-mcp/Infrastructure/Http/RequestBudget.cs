using System.Globalization;
using System.Text;

namespace AcikDava.HukukMcp;

internal sealed class RequestBudget(string directory, TimeProvider clock)
{
    internal static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan RestrictedInterval = TimeSpan.FromSeconds(4);
    internal static readonly TimeSpan ReviewInterval = TimeSpan.FromHours(24);
    private const string LockSuffix = ".lock";
    private const string StateSuffix = ".state";
    private const string StagingSuffix = ".next";
    private const string TimestampFormat = "O";
    private const string SpacingPrefix = "spacing ";

    internal Permit Acquire(string host)
    {
        FileStream? held = null;
        try
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, host);
            held = TryLock(path) ?? throw Limited(ResearchMessages.BudgetBusy);
            var now = clock.GetUtcNow();
            var state = ReadState(path);
            if (state.Until > now)
                throw Limited(ResearchMessages.Cooldown, state.Until,
                    canWait: state.IsSpacing && state.Until - now <= RestrictedInterval);

            var interval = IntervalFor(host);
            var reservedUntil = now + interval;
            SaveState(path, reservedUntil, isSpacing: true);
            return new Permit(held, path, clock, interval, reservedUntil);
        }
        catch (Exception error)
        {
            held?.Dispose();
            if (error is IOException or UnauthorizedAccessException or InvalidOperationException)
                throw Unavailable();
            throw;
        }
    }

    internal static TimeSpan IntervalFor(string host) => host switch
    {
        OfficialBudgetHosts.Yargitay or ProcurementSources.PortalHost or
            ProcurementSources.ArchiveHost or ProcurementSources.EGovernmentHost => RestrictedInterval,
        _ => MinimumInterval
    };

    internal static async Task<T> RunAfterSpacing<T>(
        Func<Task<T>> run, TimeProvider time, CancellationToken cancellation)
    {
        try { return await run(); }
        catch (ResearchFailure failure) when (failure.CanWaitForSpacing && failure.RetryAt.HasValue)
        {
            var retryAt = failure.RetryAt.Value;
            var wait = retryAt - time.GetUtcNow();
            while (wait > TimeSpan.Zero)
            {
                if (wait > RestrictedInterval)
                    throw;
                // A timer can fire before the persisted UTC deadline.
                var delay = TimeSpan.FromMilliseconds(Math.Ceiling(wait.TotalMilliseconds));
                await Task.Delay(delay, time, cancellation);
                wait = retryAt - time.GetUtcNow();
            }
            return await run();
        }
    }

    private static FileStream? TryLock(string path)
    {
        try { return new FileStream(path + LockSuffix, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
    }

    private static (DateTimeOffset Until, bool IsSpacing) ReadState(string path)
    {
        try
        {
            if (File.ReadAllLines(path + StateSuffix) is not [var entry])
                throw Unavailable();

            var isSpacing = entry.StartsWith(SpacingPrefix, StringComparison.Ordinal);
            var timestamp = isSpacing ? entry.AsSpan(SpacingPrefix.Length) : entry.AsSpan();
            if (!DateTimeOffset.TryParseExact(timestamp, TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var until))
                throw Unavailable();
            return (until, isSpacing);
        }
        catch (FileNotFoundException) { return default; }
    }

    private static void SaveState(string path, DateTimeOffset until, bool isSpacing)
    {
        using (var file = new FileStream(path + StagingSuffix, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var prefix = isSpacing ? SpacingPrefix : string.Empty;
            file.Write(Encoding.ASCII.GetBytes(prefix + until.ToString(TimestampFormat, CultureInfo.InvariantCulture)));
            file.Flush(flushToDisk: true);
        }
        File.Move(path + StagingSuffix, path + StateSuffix, overwrite: true);
    }

    private static ResearchFailure Limited(string message, DateTimeOffset? until = null, bool canWait = false) =>
        new("rate-limited", ResearchMessages.Get(message), until, canWait);
    private static ResearchFailure Unavailable() => new("budget-unavailable", ResearchMessages.Get(ResearchMessages.BudgetUnreadable));

    internal sealed class Permit(FileStream held, string path, TimeProvider clock, TimeSpan interval, DateTimeOffset reservedUntil) : IDisposable
    {
        private bool spacingChanged;

        internal void MarkDispatched()
        {
            var afterDispatch = clock.GetUtcNow() + interval;
            if (afterDispatch > reservedUntil)
            {
                reservedUntil = afterDispatch;
                spacingChanged = true;
            }
        }

        internal DateTimeOffset Defer(DateTimeOffset until)
        {
            until = until > reservedUntil ? until : reservedUntil;
            try
            {
                SaveState(path, until, isSpacing: false);
                reservedUntil = until;
                spacingChanged = false;
                return reservedUntil;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw Unavailable();
            }
        }

        internal DateTimeOffset PauseForReview() => Defer(clock.GetUtcNow() + ReviewInterval);

        public void Dispose()
        {
            try
            {
                if (spacingChanged)
                    SaveState(path, reservedUntil, isSpacing: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw Unavailable();
            }
            finally { held.Dispose(); }
        }
    }
}
