using System.Text;
using AcikDava.HukukMcp;

internal static class GovInfoRecordChecks
{
    private const string Query = "CREC-2024-04-23-pt1-PgS2943-8 | BILLSTATUS-118hr815";
    private const string Record = """
        <mods xmlns="http://www.loc.gov/mods/v3"><extension><collectionCode>CREC</collectionCode>
        <accessId>CREC-2024-04-23</accessId><congress>118</congress><volume>170</volume></extension>
        <recordInfo><recordIdentifier source="DGPO">CREC-2024-04-23</recordIdentifier></recordInfo>
        <originInfo><dateIssued>2024-04-23</dateIssued></originInfo>
        <relatedItem type="constituent"><titleInfo><title>Sample proceedings</title><partName>Senate</partName></titleInfo>
        <identifier type="uri">https://www.govinfo.gov/app/details/CREC-2024-04-23/CREC-2024-04-23-pt1-PgS2943-8</identifier>
        <identifier type="preferred citation">170 Cong. Rec. S2943</identifier><part><extent><start>S2943</start></extent></part>
        <extension><bill congress="118" type="HR" number="815" context="HEADERLINE" /></extension></relatedItem></mods>
        """;

    internal static void Run()
    {
        GovInfoPublicationSearchClient.Validate(GovInfoPublicationSearchClient.Source, Query, 1, new());
        var row = Read(Record, Query);
        if (row is not { KararNo: "170 Cong. Rec. S2943", DecisionDate: "2024-04-23", Sha256.Length: 64, Text.Length: 0 } ||
            row.Details?["referencedBillStatusId"] != "BILLSTATUS-118hr815" || row.Details["referenceContexts"] != "HEADERLINE")
            throw new InvalidOperationException("GovInfo Record must verify the requested constituent and exact bill reference.");
        if (Read(Record, Query.Split('|')[0].Trim()).Details?.ContainsKey("referencedBillStatusId") != false)
            throw new InvalidOperationException("A bill reference requires an explicit exact selector.");
        Expect("invalid-query", () => GovInfoRecordLocator.Parse("CREC-2024-02-30-pt1-PgS2943-8"));
        Expect("needs-review", () => Read(Record, Query.Replace("hr815", "hr816", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Record.Replace("<start>S2943", "<start>S2944", StringComparison.Ordinal), Query));
        Expect("source-changed", () => Read(Record.Replace("www.govinfo.gov", "example.invalid", StringComparison.Ordinal), Query));
        Console.WriteLine("GovInfo Record OK · exact issue, granule, chamber and bill reference · package hash and no body");
    }

    private static SearchDocument Read(string xml, string query) => GovInfoRecordMods.Read(
        GovInfoRecordLocator.Parse(query)!, Encoding.UTF8.GetBytes(xml), DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected Congressional Record failure {code}.");
    }
}
