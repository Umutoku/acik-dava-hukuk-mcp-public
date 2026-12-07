using System.Text;
using AcikDava.HukukMcp;

internal static class GovInfoBillStatusChecks
{
    private const string Sample = "BILLSTATUS-118hr815";
    private const string InvalidHistory = "<actions><item><text>Unrelated historical action</text></item></actions>";
    private const string Payload = """
        <billStatus>
          <bill>
            <type>HR</type>
            <number>815</number>
            <congress>118</congress>
            <title>Illustrative congressional bill</title>
            <introducedDate>2023-02-02</introducedDate>
            <latestAction><actionDate>2024-04-24</actionDate><text>Became Public Law No: 118-50.</text></latestAction>
            <laws>
              <item><type>Public Law</type><number>118-50</number></item>
              <item><type>Private Law</type><number>118-15</number></item>
              <item><type>Public Law</type><number>117-58</number></item>
            </laws>
            <actions><item><text>Unrelated historical action</text></item></actions>
          </bill>
        </billStatus>
        """;
    private const string RecentHistory = """
        <actions>
          <item><actionDate>2024-04-22</actionDate><text>Sent to the Senate.</text></item>
          <item><actionDate>2024-04-23</actionDate><text>First step on that day.</text></item>
          <item><actionDate>2024-04-24</actionDate><text>Became Public Law No: 118-50.</text></item>
          <item><actionDate>2024-04-23</actionDate><text>Second step on that day.</text></item>
          <item><actionDate>2024-04-23</actionDate><text>First step
            on that day.</text></item>
          <item><actionDate>2024-04-21</actionDate><text>Passed by the House.</text></item>
          <item><actionDate>2023-02-02</actionDate><text>Introduced.</text></item>
          <item><actionDate>2024-04-25</actionDate><text>Follows the reported latest action.</text></item>
          <item><actionDate>2023-01-01</actionDate><text>Predates introduction.</text></item>
          <item><actionDate>2024-04-31</actionDate><text>Invalid date.</text></item>
        </actions>
        """;

    internal static void Run()
    {
        var source = GovInfoBillStatusSearchClient.Source;
        GovInfoBillStatusSearchClient.Validate(source, "billstatus-118HR815", 1, new());
        Reject("invalid-query", () => GovInfoBillStatusSearchClient.Validate(source, "BILLSTATUS-107hr815", 1, new()));
        Reject("invalid-query", () => GovInfoBillStatusSearchClient.Validate(source, "BILLSTATUS-118hr815ih", 1, new()));
        Reject("invalid-query", () => GovInfoBillStatusSearchClient.Validate(source, Sample + "/..", 1, new()));
        Reject("unsupported-filter", () => GovInfoBillStatusSearchClient.Validate(source, Sample, 2, new()));

        var record = Read(Payload);
        var details = record.Details!;
        if (record.KararNo != "H.R. 815" || record.DecisionDate != "2024-04-24" || record.Text.Length != 0 ||
            record.Sha256.Length != 64 || details["relatedPublicLawNumber"] != "118-50" ||
            details["relatedPublicLawUrl"] != "https://www.govinfo.gov/app/details/PLAW-118publ50" ||
            details["introducedDate"] != "2023-02-02" || details["proof"] != "official-govinfo-bill-status-xml" ||
            details["latestAction"] != "Became Public Law No: 118-50.")
            throw new InvalidOperationException("Expected bill status and separate law link.");
        if (Read(Payload.Replace("117-58", "118-58", StringComparison.Ordinal)).Details!.ContainsKey("relatedPublicLawUrl"))
            throw new InvalidOperationException("Conflicting GovInfo law links must remain unresolved.");
        if (details.ContainsKey("recentActions"))
            throw new InvalidOperationException("Actions without dates must stay out of the reported history.");
        var recentActions = Read(Payload.Replace(InvalidHistory, RecentHistory, StringComparison.Ordinal)).Details!["recentActions"];
        string[] expectedActions =
        [
            "2024-04-24 Became Public Law No: 118-50.",
            "2024-04-23 First step on that day.",
            "2024-04-23 Second step on that day.",
            "2024-04-22 Sent to the Senate.",
            "2024-04-21 Passed by the House."
        ];
        if (!recentActions.Split('\n').SequenceEqual(expectedActions))
            throw new InvalidOperationException("Recent actions must be bounded, dated, distinct, and ordered with the publisher's same-day order.");

        Reject("source-changed", () => Read(Payload.Replace(">815<", ">816<", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(Payload.Replace("2024-04-24", "2022-04-24", StringComparison.Ordinal)));
        Reject("source-changed", () => Read("<!DOCTYPE billStatus [<!ENTITY x SYSTEM 'file:///C:/metadata'>]>" + Payload));
        Console.WriteLine("GovInfo BILLSTATUS OK · exact measure · latest and recent actions · linked public law verified separately");
    }

    private static SearchDocument Read(string xml) =>
        GovInfoBillStatusXml.Read(GovInfoBillStatusId.Parse(Sample), Encoding.UTF8.GetBytes(xml), DateTimeOffset.UnixEpoch);

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected BILLSTATUS failure {code}.");
    }
}
