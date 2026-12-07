using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AcikDava.HukukMcp;

internal static class HudocExecutionChecks
{
    private const string Application = "12345/18";
    private const string State = "TUR";
    private const string DocumentId = "CM/Del/Dec(2026)1234/H46-9E";
    private const string Empty = """{"resultcount":0,"results":[],"message":null}""";
    private const string Execution = """
        {"resultcount":1,"results":[{"columns":{"execidentifier":"004-12345","exectitle":"Sample v. Türkiye",
            "execappno":"12345/18;12346/18","execdocumenttype":"CEC","execlanguage":"ENG","execstate":"TUR",
            "execisclosed":"False","execsupervision":"ENHA","execjudgmentdateastext":"10/12/2019 00:00:00",
            "execfinaljudgmentdateastext":"11/05/2020 00:00:00"}}],"message":null}
        """;
    private const string Committee = """
        {"resultcount":1,"results":[{"columns":{"execidentifier":"CM/Del/Dec(2026)1234/H46-9E",
            "execdocumentreference":"CM/Del/Dec(2026)1234/H46-9","execappno":"12345/18","execdocumenttype":"CMDEC",
            "execlanguage":"ENG","execstate":"TUR","execpublisheddate":"2026-10-30T00:00:00",
            "execpublisheddateastext":"30/10/2026"}}],"message":null}
        """;

    internal static void Run()
    {
        var source = HudocExecutionSearchClient.Source;
        HudocExecutionSearchClient.Validate(source, Application, 1, new());
        Expect("invalid-query", () => HudocExecutionSearchClient.Validate(source, "12345/18 OR true", 1, new()));
        Expect("unsupported-filter", () => HudocExecutionSearchClient.Validate(source, Application, 2, new()));
        Expect("unsupported-filter", () => HudocExecutionSearchClient.Validate(source, Application, 1, new(From: "2020")));

        var search = HudocExecutionRecords.CaseSearch(Application);
        var item = HudocExecutionRecords.CommitteeItem(DocumentId);
        if (search.IdnHost != OfficialBudgetHosts.HudocExecution || search.AbsolutePath != "/app/query/results" ||
            !search.Query.Contains("12345%2F18", StringComparison.Ordinal) ||
            !item.Query.Contains("CM%2FDel%2FDec", StringComparison.Ordinal) ||
            !HudocExecutionRecords.RecordAddress(DocumentId).Query.StartsWith("?i=CM%2FDel%2FDec", StringComparison.Ordinal))
            throw new InvalidOperationException("HUDOC-EXEC targets must use exact escaped official lookups.");

        if (HudocExecutionRecords.Case(Bytes(Execution), Application) is not
            { Id: "004-12345", State: State, Status: "pending", Supervision: "enhanced",
                JudgmentDate: "2019-12-10", FinalJudgmentDate: "2020-05-11" })
            throw new InvalidOperationException("HUDOC-EXEC must preserve execution and judgment metadata independently.");

        var closed = Execution.Replace("False", "True", StringComparison.Ordinal).Replace("ENHA", "CLOSED", StringComparison.Ordinal);
        var standard = Execution.Replace("ENHA", "STAND", StringComparison.Ordinal);
        if (HudocExecutionRecords.Case(Bytes(closed), Application) is not { Status: "closed", Supervision: null } ||
            HudocExecutionRecords.Case(Bytes(standard), Application) is not { Status: "pending", Supervision: "standard" })
            throw new InvalidOperationException("HUDOC-EXEC must keep closure independent from the known supervision procedures.");
        if (HudocExecutionRecords.Case(Bytes(Empty), Application) is not null ||
            HudocExecutionRecords.Committee(Bytes(Empty), Application, State) is not null)
            throw new InvalidOperationException("HUDOC-EXEC must distinguish empty official results.");

        Expect("source-changed", () => HudocExecutionRecords.Case(Bytes(Execution), "2345/18"));
        Expect("source-changed", () => HudocExecutionRecords.Case(Bytes(Execution.Replace("False", "unknown", StringComparison.Ordinal)), Application));
        Expect("source-changed", () => HudocExecutionRecords.Case(Bytes("""{"resultcount":0,"results":[null]}"""), Application));
        Expect("source-changed", () => HudocExecutionRecords.Case(Bytes("{"), Application));

        var paged = Committee.Replace("\"resultcount\":1", "\"resultcount\":22", StringComparison.Ordinal);
        var indexed = HudocExecutionRecords.Committee(Bytes(paged), Application, State);
        var direct = HudocExecutionRecords.Committee(Bytes(Committee), Application, State, DocumentId);
        if (indexed is not { Reference: "CM/Del/Dec(2026)1234/H46-9", Date: "2026-10-30" } || indexed != direct)
            throw new InvalidOperationException("HUDOC-EXEC committee lookup must allow bounded indexing and verify the exact document.");
        Expect("source-changed", () => HudocExecutionRecords.Committee(Bytes(paged), Application, State, DocumentId));
        Expect("source-changed", () => HudocExecutionRecords.Committee(Bytes(Committee), Application, "FRA"));
        Expect("source-changed", () => HudocExecutionRecords.Committee(Bytes(Committee), Application, State, "other"));
        Expect("source-changed", () => HudocExecutionRecords.Committee(
            Bytes(Committee.Replace("30/10/2026", "29/10/2026", StringComparison.Ordinal)), Application, State));

        CheckCommitteeCooldown().GetAwaiter().GetResult();
    }

    private static async Task CheckCommitteeCooldown()
    {
        var budgetDirectory = Directory.CreateTempSubdirectory("hukuk-mcp-hudoc-");
        try
        {
            using var handler = new CommitteeCooldownHandler();
            using var http = new HttpClient(handler);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var clock = TimeProvider.System;
            var transport = new OfficialTransport(http, new(budgetDirectory.FullName, clock), clock);
            var client = new HudocExecutionSearchClient(transport, clock);
            var authorizations = 0;
            var result = await client.Search(new(HudocExecutionSearchClient.Source, Application, 1, new()),
                () => authorizations++, timeout.Token);
            var details = result.Documents.Single().Details!;
            if (handler.Calls != 2 || authorizations != 1 || result.IncompleteReason is null ||
                details["executionStatus"] != "pending" || details["committeeDocumentStatus"] != "unverified" ||
                details["committeeVerificationError"] != "rate-limited" || !details.ContainsKey("committeeRetryAt") ||
                details.ContainsKey("committeeDocumentVerified"))
                throw new InvalidOperationException("A Committee 429 must preserve the verified case without claiming document proof.");
        }
        finally
        {
            budgetDirectory.Delete(recursive: true);
        }
    }

    private sealed class CommitteeCooldownHandler : HttpMessageHandler
    {
        internal int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (++Calls == 1)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Execution, Encoding.UTF8, "application/json")
                });
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(45));
            return Task.FromResult(response);
        }
    }

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected HUDOC-EXEC status {code}.");
    }
}
