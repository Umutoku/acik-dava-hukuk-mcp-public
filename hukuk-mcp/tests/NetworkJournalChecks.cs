using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class NetworkJournalChecks
{
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private const string PrivateMarker = "synthetic-private";
    private const string Success = "success";
    private const string Restart = "restart";
    private const string Unavailable = "unavailable";

    internal static async Task Run(string root)
    {
        await RunChild(root, Success);
        var directory = Path.Combine(root, PublicNetworkJournal.DirectoryName);
        var first = Directory.EnumerateFiles(directory).Single();
        var original = File.ReadAllText(first);
        CheckEntry(original, OfficialBudgetHosts.Bedesten, "post", "succeeded", 200, Start);

        await RunChild(root, Restart);
        var files = Directory.GetFiles(directory);
        if (files.Length != 3 || File.ReadAllText(first) != original ||
            files.Any(file => !Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _) ||
                Path.GetExtension(file) != ".json"))
            throw new Exception("Independent process did not preserve existing records or wrote unexpected files.");

        var newRecords = files.Where(file => file != first).Select(File.ReadAllText).ToArray();
        CheckEntry(newRecords.Single(record => record.Contains("rateLimited", StringComparison.Ordinal)),
            OfficialBudgetHosts.Bedesten, "post", "rateLimited", 429, Start + RequestBudget.MinimumInterval);
        CheckEntry(newRecords.Single(record => record.Contains("failed", StringComparison.Ordinal)),
            OfficialBudgetHosts.Mevzuat, "post", "failed", null, Start + RequestBudget.MinimumInterval);

        var blockedRoot = Path.Combine(root, "blocked-journal");
        Directory.CreateDirectory(blockedRoot);
        File.WriteAllText(Path.Combine(blockedRoot, PublicNetworkJournal.DirectoryName), PrivateMarker);
        await RunChild(blockedRoot, Unavailable);
        Console.WriteLine("Network journal OK · redaction and field allowlist · independent restart · success, 429 and transport failure · denied or unavailable journal sends no request");
    }

    internal static async Task Probe(string root, string scenario)
    {
        var clock = new ManualClock { Now = Start };
        if (scenario == Success)
        {
            await Fetch(root, clock, OfficialBudgetHosts.Bedesten, HttpStatusCode.OK, null, 1);
            return;
        }
        if (scenario == Unavailable)
        {
            await Fetch(root, clock, OfficialBudgetHosts.Bedesten, HttpStatusCode.OK, PublicNetworkJournal.UnavailableCode, 0);
            return;
        }

        await Fetch(root, clock, OfficialBudgetHosts.Bedesten, HttpStatusCode.OK, "rate-limited", 0);
        clock.Now += RequestBudget.MinimumInterval;
        await Fetch(root, clock, OfficialBudgetHosts.Bedesten, HttpStatusCode.TooManyRequests, "rate-limited", 1);
        await Fetch(root, clock, OfficialBudgetHosts.Mevzuat, null, "unavailable", 1);
    }

    private static async Task Fetch(string root, ManualClock clock, string host, HttpStatusCode? status, string? error, int calls)
    {
        var handler = new StubHandler(_ =>
        {
            if (status is null)
                throw new HttpRequestException(PrivateMarker + "-exception");

            var reply = new HttpResponseMessage(status.Value)
            {
                Content = new StringContent(PrivateMarker + "-response", new MediaTypeHeaderValue("application/json"))
            };
            reply.Headers.TryAddWithoutValidation("X-Synthetic", PrivateMarker + "-response-header");
            reply.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
            return reply;
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(root, clock), clock, new PublicNetworkJournal(root));
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://{host}/{PrivateMarker}-path?q={PrivateMarker}-query")
        {
            Content = new StringContent(PrivateMarker + "-body")
        };
        request.Headers.TryAddWithoutValidation("X-Synthetic", PrivateMarker + "-request-header");
        var consumed = 0;
        string? actual = null;
        try { await transport.Fetch(request, 128, "application/json", CancellationToken.None, () => consumed++); }
        catch (ResearchFailure failure) { actual = failure.Code; }
        if (actual != error || handler.Calls != calls || consumed != calls)
            throw new Exception($"Unexpected transport result: {actual}, HTTP sends {handler.Calls}, approval uses {consumed}.");
    }

    private static void CheckEntry(string raw, string host, string method, string outcome, int? status, DateTimeOffset timestamp)
    {
        using var document = JsonDocument.Parse(raw);
        var entry = document.RootElement;
        string[] fields = ["host", "httpStatus", "method", "outcome", "timestampUtc"];
        if (raw.Contains(PrivateMarker, StringComparison.Ordinal) ||
            !entry.EnumerateObject().Select(value => value.Name).Order(StringComparer.Ordinal).SequenceEqual(fields) ||
            entry.GetProperty("host").GetString() != host || entry.GetProperty("method").GetString() != method ||
            entry.GetProperty("outcome").GetString() != outcome || entry.GetProperty("timestampUtc").GetDateTimeOffset() != timestamp ||
            (status is null ? entry.GetProperty("httpStatus").ValueKind != JsonValueKind.Null :
                entry.GetProperty("httpStatus").GetInt32() != status))
            throw new Exception("Network journal contains an unexpected value or field.");
    }

    private static async Task RunChild(string root, string scenario)
    {
        var command = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        string[] arguments = [typeof(NetworkJournalChecks).Assembly.Location, "--journal-probe", root, scenario];
        foreach (var argument in arguments)
            command.ArgumentList.Add(argument);
        using var process = Process.Start(command) ?? throw new Exception("Could not start the independent journal process.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if (!process.HasExited) process.Kill(); }
        if (process.ExitCode != 0)
            throw new Exception($"Independent journal process failed: {scenario}.");
    }
}
