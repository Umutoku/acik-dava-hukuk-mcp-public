using System.Text;
using AcikDava.HukukMcp;

internal static class GovInfoPublicationChecks
{
    private const string LawPackage = "PLAW-118publ50";
    private const string BillPackage = "BILLS-118hr815ih";
    private const string ReportPackage = "CRPT-118hrpt888";
    private const string TreatyPackage = "CDOC-119tdoc2";
    private const string LawPdf = "https://www.govinfo.gov/content/pkg/PLAW-118publ50/pdf/PLAW-118publ50.pdf";
    private static readonly DateTimeOffset Clock = new(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);

    internal static void Run()
    {
        var source = GovInfoPublicationSearchClient.Source;
        GovInfoPublicationSearchClient.Validate(source, "plaw-118PUBL50", 1, new());
        GovInfoPublicationSearchClient.Validate(source, "bills-118HR815IH", 1, new());
        GovInfoPublicationSearchClient.Validate(source, "crpt-118HRPT888", 1, new());
        GovInfoPublicationSearchClient.Validate(source, "CRPT-109srpt322", 1, new());
        GovInfoPublicationSearchClient.Validate(source, "cdoc-119TDOC2", 1, new());
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "CRPT-103srpt322", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "CRPT-118hrpt888-pt1", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "CRPT-118erpt888", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "CDOC-96tdoc2", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "CDOC-119tdoc2-pt1", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "CDOC-119sdoc2", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "BILLS-118hr815", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, "PLAW-118pvt50", 1, new()));
        Reject("invalid-query", () => GovInfoPublicationSearchClient.Validate(source, $"{LawPackage}/../../", 1, new()));
        Reject("unsupported-filter", () => GovInfoPublicationSearchClient.Validate(source, LawPackage, 2, new()));
        Reject("unsupported-filter", () => GovInfoPublicationSearchClient.Validate(source, LawPackage, 1, new(From: "2024-04-24")));

        var law = GovInfoPublicationId.Parse(LawPackage);
        var bill = GovInfoPublicationId.Parse(BillPackage);
        var lawMeta = Record(law, "2024-04-24", """
            <number>50</number>
            <bill congress="118" number="815" priority="primary" type="HR"/>
            <bill congress="118" number="815" priority="primary" type="HR"/>
            <bill congress="118" number="71" priority="reference" type="HCONRES"/>
            """, LawPdf);
        var billMeta = Record(bill, "2023-02-02", """
            <billNumber>815</billNumber>
            <billVersion>ih</billVersion>
            <shortTitle type="measure">Illustrative bill</shortTitle>
            """,
            "https://example.invalid/content/pkg/BILLS-118hr815ih/pdf/BILLS-118hr815ih.pdf");
        var enacted = Read(law, lawMeta);
        var proposed = Read(bill, billMeta);
        Require(enacted, "us-federal-public-law", "Public Law 118-50", "2024-04-24");
        Require(proposed, "us-congressional-bill-version", "H.R. 815", "2023-02-02");
        if (enacted.Details!["relatedBillNumber"] != "H.R. 815" || enacted.Details["pdfUrl"] != LawPdf ||
            enacted.Details.ContainsKey("publicationDate") ||
            proposed.Details!["billVersion"] != "ih" || proposed.Details["shortTitles"] != "Illustrative bill" ||
            proposed.Details.ContainsKey("approvalDate") ||
            proposed.Details.ContainsKey("pdfUrl"))
            throw new InvalidOperationException("GovInfo distinguished publication renderings incorrectly.");

        Reject("source-changed", () => Read(bill, lawMeta));
        Reject("source-changed", () => Read(bill, billMeta.Replace(">ih<", ">eas<", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(law, lawMeta.Replace("<congress>118", "<congress>119", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(law, lawMeta.Replace("2024-04-24", "2024-04-31", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(law, "<!DOCTYPE mods [<!ENTITY redirect SYSTEM 'file:///C:/metadata'>]>" + lawMeta));
        CheckReport();
        CheckTreaty();
        Console.WriteLine("GovInfo OK · exact package, bill version, slip law, congressional report and Senate treaty document · metadata-only digest · wrong identity and citation isolated");
    }

    private static void CheckTreaty()
    {
        var treaty = GovInfoPublicationId.Parse(TreatyPackage);
        const string pdf = "https://www.govinfo.gov/content/pkg/CDOC-119tdoc2/pdf/CDOC-119tdoc2.pdf";
        var xml = Record(treaty, "2026-09-14", "<chamber>SENATE</chamber><number>2</number>", pdf).Replace("</mods>", """
            <identifier type="preferred citation">Treaty Doc. 119-2</identifier>
            <extension><accessId>CDOC-119tdoc2</accessId><summary>Full treaty body stays out.</summary></extension>
            </mods>
            """, StringComparison.Ordinal);
        var row = Read(treaty, xml);
        Require(row, "us-senate-treaty-document", "Treaty Doc. 119-2", "2026-09-14");
        if (row.Details!["recordScope"] != "submitted-to-us-senate" || row.Details["chamber"] != "SENATE" ||
            row.Details["publicationDate"] != "2026-09-14" || row.Details["pdfUrl"] != pdf ||
            row.Details.ContainsKey("approvalDate") || row.Details.ContainsKey("effectiveDate") ||
            row.Details.Values.Any(value => value.Contains("Full treaty body", StringComparison.Ordinal)))
            throw new InvalidOperationException("Treaty metadata must preserve Senate submission scope without exposing body text.");
        Reject("source-changed", () => Read(treaty, xml.Replace(">TDOC<", ">SDOC<", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(treaty, xml.Replace(">SENATE<", ">HOUSE<", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(treaty, xml.Replace("Treaty Doc. 119-2", "Treaty Doc. 119-3", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(treaty, xml.Replace("<number>2", "<number>3", StringComparison.Ordinal)));
    }

    private static void CheckReport()
    {
        var report = GovInfoPublicationId.Parse(ReportPackage);
        const string reportPdf = "https://www.govinfo.gov/content/pkg/CRPT-118hrpt888/pdf/CRPT-118hrpt888.pdf";
        var xml = Record(report, "2024-12-17", """
            <chamber>HOUSE</chamber>
            <number>888</number>
            <bill congress="118" number="5840" context="PRIMARY" type="HR"/>
            <bill congress="118" number="3959" context="OTHER" type="S"/>
            <bill congress="117" number="1" context="PRIMARY" type="S"/>
            """, reportPdf).Replace("</mods>", """
            <identifier type="preferred citation">H. Rept. 118-888</identifier>
            <abstract>Body content is not exposed.</abstract>
            </mods>
            """, StringComparison.Ordinal);
        var row = Read(report, xml);
        Require(row, "us-congressional-report", "H. Rept. 118-888", "2024-12-17");
        if (row.Details!["relatedBillNumber"] != "H.R. 5840" || row.Details["relatedBillStatusId"] != "BILLSTATUS-118hr5840" ||
            row.Details["chamber"] != "HOUSE" || row.Details["pdfUrl"] != reportPdf || row.Details.ContainsKey("approvalDate"))
            throw new InvalidOperationException("Report metadata must distinguish its bill reference from enactment status.");

        var noPrimary = Read(report, xml.Replace("context=\"PRIMARY\"", "context=\"OTHER\"", StringComparison.Ordinal));
        var conflicting = Read(report, xml.Replace("3959\" context=\"OTHER\"", "3959\" context=\"PRIMARY\"", StringComparison.Ordinal));
        if (noPrimary.Details!.ContainsKey("relatedBillStatusId") || conflicting.Details!.ContainsKey("relatedBillNumber"))
            throw new InvalidOperationException("Absent and conflicting PRIMARY references must stay unresolved.");
        Reject("source-changed", () => Read(report, xml.Replace("HOUSE", "SENATE", StringComparison.Ordinal)));
        Reject("source-changed", () => Read(report, xml.Replace("H. Rept. 118-888", "H. Rept. 118-889", StringComparison.Ordinal)));
    }

    private static string Record(GovInfoPublicationId id, string date, string typeFields, string pdf) => $"""
        <mods xmlns="http://www.loc.gov/mods/v3" version="3.3">
          <titleInfo><title>Illustrative text</title></titleInfo>
          <extension><collectionCode>{id.Collection}</collectionCode></extension>
          <recordInfo><recordIdentifier source="DGPO">{id.Package}</recordIdentifier></recordInfo>
          <identifier type="uri">{id.DetailsAddress.AbsoluteUri}</identifier>
          <originInfo><publisher>U.S. Government Publishing Office</publisher><dateIssued>{date}</dateIssued></originInfo>
          <location><url>{pdf}</url></location>
          <extension>
            <docClass>{id.DocumentClass}</docClass>
            <accessId>{id.Package}</accessId>
            <congress>{id.Congress}</congress>
            {typeFields}
          </extension>
        </mods>
        """;

    private static SearchDocument Read(GovInfoPublicationId id, string xml) =>
        GovInfoPublicationMods.Read(id, Encoding.UTF8.GetBytes(xml), Clock);

    private static void Require(SearchDocument row, string kind, string number, string date)
    {
        if (row.Details!["documentKind"] != kind || row.KararNo != number || row.DecisionDate != date ||
            row.Details["proof"] != "official-govinfo-mods" || row.Details["hashScope"] != "mods-xml" ||
            row.Text.Length != 0 || row.Sha256.Length != 64)
            throw new InvalidOperationException("Expected verified GovInfo metadata.");
    }

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected GovInfo failure {code}.");
    }
}
