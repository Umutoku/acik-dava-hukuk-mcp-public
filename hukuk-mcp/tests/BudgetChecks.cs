using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using AcikDava.HukukMcp;

internal static class BudgetChecks
{
    private const string Limited = "rate-limited";
    private const string Ok = "ok";
    private const int ExpectedHostCount = 97;
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static string Address(string host) => "https://" + host + "/";

    internal static async Task Run(string root)
    {
        await CheckHostInventory(Path.Combine(root, "inventory"));
        await CheckProcesses(Path.Combine(root, "processes"));
        await CheckRetryAfter(Path.Combine(root, "retry"));
        await CheckIndependentHosts(Path.Combine(root, "independent-hosts"));
        await CheckOldState(Path.Combine(root, "legacy"));
        await CheckFollowing(Path.Combine(root, "following"));
        await CheckDispatchSpacing(Path.Combine(root, "dispatch"));
        Console.WriteLine($"Budget OK · {ExpectedHostCount} independent HTTPS hosts · cross-process same-host lock · isolated 429 and Retry-After · continuations");
    }

    private static async Task CheckHostInventory(string root)
    {
        using var source = typeof(BudgetChecks).Assembly.GetManifestResourceStream("NetworkInventory")!;
        using var reader = new StreamReader(source);
        var hosts = Regex.Matches(await reader.ReadToEndAsync(), @"\|\s+\x60(?:GET|POST) https://(?<host>[^/ ]+)/")
            .Select(match => match.Groups["host"].Value).Distinct().Order(StringComparer.Ordinal).ToArray();
        if (hosts.Length != ExpectedHostCount || !hosts.SequenceEqual(OfficialBudgetHosts.Hosts.Order(StringComparer.Ordinal)) ||
            !hosts.SequenceEqual(hosts.Select(host => OfficialBudgetHosts.Resolve(new Uri(Address(host))))))
            throw new Exception("Live request inventory and transport budget mapping have drifted.");

        for (var i = 0; i < hosts.Length; i++)
        {
            var clock = new ManualClock { Now = Start };
            var directory = Path.Combine(root, i.ToString(CultureInfo.InvariantCulture));
            var address = Address(hosts[i]);
            await CheckFetch(directory, clock, address, Ok, null, Success, 1);
            var restricted = hosts[i] is "karararama-services.yargitay.gov.tr" or "ekapv2.kik.gov.tr" or
                "ekap.kik.gov.tr" or "www.turkiye.gov.tr";
            var interval = TimeSpan.FromSeconds(restricted ? 4 : 2);
            await CheckFetch(directory, clock, address, Limited, Start + interval, Success);
            clock.Now += interval;
            await CheckFetch(directory, clock, address, Ok, null, Success, 1);
        }
        var rejected = new[] { "https://example.invalid/", "http://" + OfficialBudgetHosts.Bedesten + "/",
            "https://" + OfficialBudgetHosts.Bedesten + ":444/" };
        foreach (var address in rejected)
            await CheckFetch(root, new() { Now = Start }, address, "unsupported-source", null, Success);
    }

    private static async Task CheckProcesses(string root)
    {
        var budget = new RequestBudget(root, new ManualClock { Now = Start });
        var bedesten = Address(OfficialBudgetHosts.Bedesten);
        using (budget.Acquire(OfficialBudgetHosts.Bedesten))
        {
            await Child(root, Address(OfficialBudgetHosts.Mevzuat), Start, Ok, null, 1);
            await Child(root, bedesten, Start, Limited, null);
            await Child(root, bedesten + "mevzuat/mevzuatMaddeTree", Start, Limited, null);
            using (budget.Acquire(LegislativeSources.GazetteHost))
            {
                await Child(root, Address(LegislativeSources.GazetteAlias), Start, Ok, null, 1);
                await Child(root, ProcurementSources.Portal, Start, Ok, null, 1);
            }
        }
        await Child(root, bedesten, Start, Limited, Start + RequestBudget.MinimumInterval);
        await Child(root, bedesten, Start + RequestBudget.MinimumInterval, Ok, null, 1);
    }

    private static async Task CheckRetryAfter(string root)
    {
        var bedesten = Address(OfficialBudgetHosts.Bedesten);
        var delta = Path.Combine(root, "delta");
        await Child(delta, bedesten, Start, Limited, Start.AddSeconds(90), 1, "429", "90");
        await Child(delta, bedesten, Start.AddSeconds(89), Limited, Start.AddSeconds(90));
        CheckProviderWait(delta, Start.AddSeconds(89), Start.AddSeconds(90));
        await Child(delta, Address(OfficialBudgetHosts.Mevzuat), Start.AddSeconds(89), Ok, null, 1);
        await Child(delta, bedesten, Start.AddSeconds(90), Ok, null, 1);

        var date = Path.Combine(root, "http-date");
        await Child(date, ProcurementSources.Portal, Start, Limited, Start.AddMinutes(3), 1, "429",
            Start.AddMinutes(3).ToString("R", CultureInfo.InvariantCulture));
        await Child(date, ProcurementSources.Portal, Start.AddMinutes(2), Limited, Start.AddMinutes(3));
        await Child(date, ProcurementSources.Archive, Start.AddMinutes(2), Ok, null, 1);
        await Child(date, ProcurementSources.Portal, Start.AddMinutes(3), Ok, null, 1);

        (string Case, string[] Headers)[] badHeaders = [("missing", []), ("invalid", ["-5"]), ("duplicate", ["5", "100"])];
        foreach (var (name, headers) in badHeaders)
        {
            var directory = Path.Combine(root, name);
            await CheckFetch(directory, new() { Now = Start }, bedesten, Limited, Start + RequestBudget.ReviewInterval,
                () => Reply(HttpStatusCode.TooManyRequests, headers), 1);
            await Child(directory, bedesten, Start.AddHours(23), Limited, Start + RequestBudget.ReviewInterval);
        }
        await CheckFetch(Path.Combine(root, "past"), new() { Now = Start }, bedesten, Limited, Start + RequestBudget.MinimumInterval,
            () => Reply(HttpStatusCode.TooManyRequests, [Start.AddSeconds(-10).ToString("R", CultureInfo.InvariantCulture)]), 1);
        await CheckFetch(Path.Combine(root, "zero"), new() { Now = Start }, bedesten, Limited, Start + RequestBudget.MinimumInterval,
            () => Reply(HttpStatusCode.TooManyRequests, ["0"]), 1);
        CheckProviderWait(Path.Combine(root, "zero"), Start.AddSeconds(1), Start + RequestBudget.MinimumInterval);
        await CheckFetch(Path.Combine(root, "unavailable"), new() { Now = Start }, bedesten, Limited, Start.AddSeconds(120),
            () => Reply(HttpStatusCode.ServiceUnavailable, ["120"]), 1);
        await CheckFetch(Path.Combine(root, "denied"), new() { Now = Start }, bedesten, "blocked", Start + RequestBudget.ReviewInterval,
            () => Reply(HttpStatusCode.Forbidden, []), 1);
    }

    private static void CheckProviderWait(string directory, DateTimeOffset now, DateTimeOffset until)
    {
        var budget = new RequestBudget(directory, new ManualClock { Now = now });
        try { using var permit = budget.Acquire(OfficialBudgetHosts.Bedesten); }
        catch (ResearchFailure failure) when (failure.Code == Limited && failure.RetryAt == until && !failure.CanWaitForSpacing)
        {
            return;
        }
        throw new Exception("A persisted provider cooldown must never permit automatic continuation.");
    }

    private static async Task CheckIndependentHosts(string root)
    {
        (string Host, string Alias)[] groups =
        [
            (OfficialBudgetHosts.Seddk, OfficialBudgetHosts.SeddkAlias),
            (OfficialBudgetHosts.TurkPatent, OfficialBudgetHosts.TurkPatentRegistry),
            (BulletinSources.SpkHost, OfficialBudgetHosts.SpkLegislation),
            (OfficialBudgetHosts.Aym, OfficialBudgetHosts.AymPolitical),
            (OfficialBudgetHosts.Hudoc, OfficialBudgetHosts.HudocExecution),
            (OfficialBudgetHosts.EuCompetitionPolicy, OfficialBudgetHosts.EuCompetitionOpenData)
        ];
        foreach (var (host, alias) in groups)
        {
            var directory = Path.Combine(root, host);
            var retry = Start.AddSeconds(30);
            await Child(directory, Address(host), Start, Limited, retry, 1, "429", "30");
            await Child(directory, Address(alias), Start, Ok, null, 1);
            await Child(directory, Address(host), Start.AddSeconds(29), Limited, retry);
            await Child(directory, Address(alias), retry, Ok, null, 1);
            await Child(directory, Address(host), retry, Ok, null, 1);
        }
    }

    private static async Task CheckOldState(string root)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ".global-budget.state"), "legacy");
        File.WriteAllText(Path.Combine(root, LegislativeSources.ParliamentCdnHost + ".state"), "malformed");
        await Child(root, LegislativeSources.Parliament, Start, Ok, null, 1);
        await Child(root, Address(LegislativeSources.ParliamentCdnHost), Start, "budget-unavailable", null);
    }

    private static async Task CheckFollowing(string root)
    {
        var handler = new StubHandler(_ => Success());
        using var http = new HttpClient(handler);
        var clock = TimeProvider.System;
        var transport = new OfficialTransport(http, new(root, clock), clock);
        using var first = new HttpRequestMessage(HttpMethod.Get, LegislativeSources.Parliament);
        using var second = new HttpRequestMessage(HttpMethod.Get, LegislativeSources.Parliament);
        using var distinct = new HttpRequestMessage(HttpMethod.Get, Address(LegislativeSources.ParliamentCdnHost));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var started = Stopwatch.GetTimestamp();
        await transport.Fetch(first, 128, "application/json", timeout.Token);
        await transport.FetchFollowing(first.RequestUri!, distinct, 128, "application/json", timeout.Token);
        await transport.FetchFollowing(first.RequestUri!, second, 128, "application/json", timeout.Token);
        if (handler.Calls != 3 || Stopwatch.GetElapsedTime(started) < RequestBudget.MinimumInterval - TimeSpan.FromMilliseconds(50))
            throw new Exception("A same-host continuation skipped the request interval.");
    }

    private static async Task CheckDispatchSpacing(string root)
    {
        var clock = new ManualClock { Now = Start };
        var handler = new StubHandler(_ => Success());
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new(root, clock), clock);
        var address = Address(OfficialBudgetHosts.Bedesten);
        var dispatchedAt = Start.AddMilliseconds(750);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        await transport.Fetch(request, 128, "application/json", CancellationToken.None, () => clock.Now = dispatchedAt);
        await CheckFetch(root, new() { Now = Start + RequestBudget.MinimumInterval }, address, Limited,
            dispatchedAt + RequestBudget.MinimumInterval, Success);
        await CheckFetch(root, new() { Now = dispatchedAt + RequestBudget.MinimumInterval }, address, Ok, null, Success, 1);
    }

    private static async Task Child(string directory, string address, DateTimeOffset now, string code, DateTimeOffset? retry, int calls = 0,
        string status = "200", string header = "-")
    {
        var command = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        string[] args = [typeof(BudgetChecks).Assembly.Location, "--budget-probe", directory, address,
            now.ToString("O", CultureInfo.InvariantCulture), code, retry?.ToString("O", CultureInfo.InvariantCulture) ?? "-",
            calls.ToString(CultureInfo.InvariantCulture), status, header];
        foreach (var argument in args)
            command.ArgumentList.Add(argument);
        using var process = Process.Start(command) ?? throw new Exception("Could not start the independent budget process.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if (!process.HasExited) process.Kill(); }
        if (process.ExitCode != 0)
            throw new Exception($"Independent process failed: {address} {code} {retry}.");
    }

    internal static Task Probe(string root, string address, string now, string code, string retry, string calls, string status, string header) =>
        CheckFetch(root, new() { Now = DateTimeOffset.ParseExact(now, "O", CultureInfo.InvariantCulture) }, address, code,
            retry == "-" ? null : DateTimeOffset.ParseExact(retry, "O", CultureInfo.InvariantCulture),
            () => Reply((HttpStatusCode)int.Parse(status, CultureInfo.InvariantCulture), header == "-" ? [] : [header]),
            int.Parse(calls, CultureInfo.InvariantCulture));

    private static async Task CheckFetch(string directory, ManualClock clock, string address, string code, DateTimeOffset? retry,
        Func<HttpResponseMessage> reply, int expectedCalls = 0)
    {
        var handler = new StubHandler(_ => reply());
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new(directory, clock), clock);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        var actual = Ok;
        DateTimeOffset? actualRetry = null;
        var consumed = 0;
        try { await transport.Fetch(request, 128, "application/json", CancellationToken.None, () => consumed++); }
        catch (ResearchFailure failure) { (actual, actualRetry) = (failure.Code, failure.RetryAt); }
        if (actual != code || actualRetry != retry || handler.Calls != expectedCalls || consumed != expectedCalls)
            throw new Exception($"{address}: expected ({code}, {retry:O}, {expectedCalls}); got ({actual}, {actualRetry:O}, {handler.Calls}, auth {consumed}).");
    }

    private static HttpResponseMessage Success() => Reply(HttpStatusCode.OK, []);

    private static HttpResponseMessage Reply(HttpStatusCode status, string[] headers)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent("{}", new MediaTypeHeaderValue("application/json")) };
        if (headers.Length > 0)
            response.Headers.TryAddWithoutValidation("Retry-After", headers);
        return response;
    }
}
