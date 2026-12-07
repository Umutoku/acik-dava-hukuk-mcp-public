using System.Text;
using AcikDava.HukukMcp;
using static AcikDava.HukukMcp.InternationalDisputeSearchClient;

internal static class InternationalDisputeChecks
{
    private static readonly DateTimeOffset RetrievedAt = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    internal static void Run()
    {
        CheckWto();
        CheckIcsid();
        CheckWipo();
        Console.WriteLine("International disputes OK · WTO exact case and award · ICSID public award links only · WIPO PDF identity · wrong-source rejection");
    }

    private static void CheckWto()
    {
        const string html = """
            <meta property="og:title" content="WTO | dispute settlement - DS583: A sample dispute">
            <meta property="og:description" content="On 2 April 2019, the European Union requested consultations with the respondent.">
            <div class="centerCol"><h2 id="summary">Summary of the dispute to date</h2></div>
            """;
        var query = Parse(WtoSource, "DS583");
        var item = InternationalDisputeHtml.WtoCase(query, Encoding.UTF8.GetBytes(html), RetrievedAt).Documents.Single();
        if (item.DecisionDate.Length != 0 || item.Details?["consultationsRequestedOn"] != "2019-04-02" ||
            item.Url != "https://www.wto.org/english/tratop_e/dispu_e/cases_e/ds583_e.htm")
            throw new InvalidOperationException("Expected WTO case, with consultation date distinct from award date");

        const string cover = "WT/DS583/ARB25 25 July 2022 AWARD OF THE ARBITRATORS";
        if (InternationalDisputePdf.ReadWto("DS583", cover) != "2022-07-25" ||
            Parse(WtoSource, "DS583 | 583-13_e.pdf").Media != "application/pdf")
            throw new InvalidOperationException("Expected dated WTO award");
        Reject("source-changed", () => InternationalDisputePdf.ReadWto("DS584", cover));
        Reject("source-changed", () => InternationalDisputePdf.ReadWto("DS583", "WT/DS583/R 25 July 2022 PANEL REPORT"));
        Reject("invalid-query", () => Parse(WtoSource, "DS583 | 584-13_e.pdf"));
        Reject("invalid-query", () => Parse(WtoSource, "DS583 | ../583-13_e.pdf"));
        Reject("unsupported-filter", () => Validate(WtoSource, "DS583", 2, new()));
    }

    private static void CheckIcsid()
    {
        const string html = """
            <div class="case__detail">
                <h1>Claimant v. Respondent (ICSID Case No. ARB/15/31)</h1>
                <div id="proceeding"><ul class="proceedingcaseproceedings">
                    <h3>(a) Original Proceeding</h3>
                    <ul>
                        <li class="row"><label>Date Registered:</label><div class="rightcol">July 30, 2015</div></li>
                        <li class="row"><label>Status of Proceeding:</label><div class="rightcol">Concluded</div></li>
                    </ul>
                    <h3>(b) Annulment Proceeding</h3>
                    <ul>
                        <li class="row"><label>Date Registered:</label><div class="rightcol">July 5, 2024</div></li>
                        <li class="row"><label>Status of Proceeding:</label><div class="rightcol">Pending</div></li>
                    </ul>
                </ul></div>
                <div id="materials">
                    <h3>(a) Original Proceeding</h3>
                    <h4>Published Decisions</h4>
                    <p><span>Award of the Tribunal (March 7, 2024)</span><a href="https://icsidfiles.worldbank.org/icsid/ICSIDBLOBS/OnlineAwards/C4706/DS24_En.pdf">English (Original)</a></p>
                    <h4>Available on the ICSID Website</h4>
                    <p><span>Award of the Tribunal (March 8, 2024)</span><a href="https://outside.invalid/icsid/ICSIDBLOBS/OnlineAwards/C4706/DS26_En.pdf">English (Original)</a></p>
                    <p><span>Award of the Tribunal (March 8, 2024)</span><a href="https://icsidfiles.worldbank.org/icsid/ICSIDBLOBS/OnlineAwards/C4706/DS25_En.pdf">English (Original)</a></p>
                    <p><span>Request for Arbitration (July 30, 2015)</span><a href="https://icsidfiles.worldbank.org/icsid/ICSIDBLOBS/OnlineAwards/C4706/DS27_En.pdf">English (Original)</a></p>
                </div>
            </div>
            """;
        var bytes = Encoding.UTF8.GetBytes(html);
        var item = InternationalDisputeHtml.Icsid(Parse(IcsidSource, "ARB/15/31"), bytes, RetrievedAt).Documents.Single();
        if (item.Title.Contains("Claimant", StringComparison.Ordinal) || item.Details?["registeredOn"] != "2015-07-30" ||
            item.Details["proceedingStatus"] != "Concluded" || item.Details["proceedingStatusScope"] != "original-proceeding" ||
            item.DecisionDate.Length != 0)
            throw new InvalidOperationException("Expected public case facts and separate registration date");
        var award = InternationalDisputeHtml.Icsid(Parse(IcsidSource, "ARB/15/31 | award"), bytes, RetrievedAt).Documents.Single();
        if (award.DecisionDate != "2024-03-08" || !award.Url.EndsWith("DS25_En.pdf", StringComparison.Ordinal) ||
            award.Details?["documentAvailability"] != "publisher-listed-pdf" || award.Sha256.Length != 0 || award.Text.Length != 0)
            throw new InvalidOperationException("Expected a publisher-listed award citation without content or hash");
        Reject("source-changed", () => InternationalDisputeHtml.Icsid(Parse(IcsidSource, "ARB/15/32"), bytes, RetrievedAt));
        var noOriginalRegistration = Encoding.UTF8.GetBytes(html.Replace("July 30, 2015", "Unavailable", StringComparison.Ordinal));
        Reject("source-changed", () => InternationalDisputeHtml.Icsid(Parse(IcsidSource, "ARB/15/31"), noOriginalRegistration, RetrievedAt));
        Reject("invalid-query", () => Parse(IcsidSource, "ARB/15/31 | private"));
    }

    private static void CheckWipo()
    {
        const string first = "ADMINISTRATIVE PANEL DECISION Case No. D2024-0001";
        const string last = "Sole Panelist Date: February 19, 2024";
        if (InternationalDisputePdf.ReadWipo("D2024-0001", first, last) != "2024-02-19" ||
            !Parse(WipoSource, "d2024-0001").Url.AbsolutePath.EndsWith("/2024/d2024-0001.pdf", StringComparison.Ordinal))
            throw new InvalidOperationException("Expected WIPO panel citation");
        Reject("source-changed", () => InternationalDisputePdf.ReadWipo("D2024-0001", first, last + " Date: March 1, 2024"));
        Reject("source-changed", () => InternationalDisputePdf.ReadWipo("D2024-0002", first, last));
        Reject("invalid-query", () => Parse(WipoSource, "https://www.wipo.int/d2024-0001.pdf"));
    }

    private static void Reject(string code, Action work)
    {
        try { work(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
