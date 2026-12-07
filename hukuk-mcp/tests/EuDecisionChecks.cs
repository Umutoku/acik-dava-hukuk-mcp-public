using System.Text;
using AcikDava.HukukMcp;

internal static class EuDecisionChecks
{
    internal static void Run()
    {
        CheckCompetition();
        CheckEdpb();
    }

    private static void CheckCompetition()
    {
        var request = new SearchRequest(EuDecisionSearchClient.CompetitionSource, "AT.40547", 1,
            new SearchFilters(From: "2022-11-29", To: "2022-11-29"));
        var capture = Bytes("""
            <main><div class="ecl-accordion__content">
              <h4>40547 – Fixture cartel</h4><h5>29.11.2022</h5><ul>
                <li><a href="https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=OJ:C_202301481">Summary decision</a></li>
                <li><a href="https://ec.europa.eu/competition/antitrust/cases1/202330/AT_40547_12345_8.pdf">Non-confidential version of the decision (settlement)</a></li>
                <li><a href="https://ec.europa.eu/competition/antitrust/cases1/202330/AT_40548_12345_8.pdf">Non-confidential version of the decision (settlement)</a></li>
                <li><a href="https://external.invalid/competition/antitrust/cases1/202330/AT_40547_12345_8.pdf">Non-confidential version of the decision</a></li>
                <li><a href="https://ec.europa.eu/competition/antitrust/cases1/202330/AT_40547_6789_6.pdf">No public version available</a></li>
              </ul><h5>28.11.2022</h5><ul>
                <li><a href="https://ec.europa.eu/competition/antitrust/cases1/202330/AT_40547_456_8.pdf">Provisional non-confidential version of the decision</a></li>
              </ul>
            </div></main>
            """);
        var result = EuCompetitionCartelArchive.Parse(request, capture, DateTimeOffset.UnixEpoch);
        var decision = result.Documents.Single();
        if (decision.EsasNo != "AT.40547" || decision.DecisionDate != "2022-11-29" ||
            decision.Details?["publicationVersion"] != "non-confidential" || decision.Details["decisionType"] != "settlement" ||
            !decision.Details["officialJournalSummaryUrl"].StartsWith("https://eur-lex.europa.eu/", StringComparison.Ordinal) ||
            !decision.Url.EndsWith("40547_12345_8.pdf", StringComparison.Ordinal) || decision.Text.Length != 0 || decision.Sha256.Length != 0)
            throw new InvalidOperationException("The Commission archive fixture no longer distinguishes the listed decision and the journal summary.");
        var all = EuCompetitionCartelArchive.Parse(request with { Query = "fixture cartel", Filters = new() }, capture, DateTimeOffset.UnixEpoch);
        var provisional = all.Documents.Single(row => row.Details?["publicationVersion"] == "provisional-non-confidential");
        if (all.Documents.Count != 2 || provisional.DecisionDate.Length != 0 || provisional.Details!.ContainsKey("officialJournalSummaryUrl"))
            throw new InvalidOperationException("Uncorroborated archive entry dates and out-of-scope links must remain separate.");
        ExpectChanged(() => EuCompetitionCartelArchive.Parse(request, Bytes("<main>Error</main>"), DateTimeOffset.UnixEpoch));
    }

    private static void CheckEdpb()
    {
        var request = new SearchRequest(EuDecisionSearchClient.EdpbSource, "18-5-5", 1, new());
        var capture = Bytes("""
            <main><div id="view-cm-overview-national-decisions__main-content">
              <div class="view-cm-overview-national-decisions__row">
                <h3 class="consistency-mechanism-teaser__title">Decision in Fixture inquiry 18-5-5</h3>
                <div class="consistency-mechanism-teaser__date-value"><time datetime="2023-01-12T12:00:00Z">12 January 2023</time></div>
                <div class="consistency-mechanism-teaser__competent-sa-value"><span class="member-country-token__code">ie</span></div>
                <div class="file__title"><a type="application/pdf" href="https://external.invalid/system/files/2023-01/private.pdf">Wrong host</a></div>
                <div class="file__title"><a type="application/pdf" href="/system/files/2023-01/fixture_redacted_en.pdf">National published PDF</a></div>
                <div class="file__title"><a type="application/pdf" href="/system/files/2023-01/fixture_redacted_fr.pdf">Second official language</a></div>
                <div class="consistency-mechanism-teaser__related-links-value"><a href="/documents/edpb-binding-decisions/binding-decision-32022_en">Related Board decision</a></div>
              </div>
              <ul><li class="pager__item--next"><a href="?page=1">Next</a></li></ul>
            </div></main>
            """);
        var page = EdpbNationalDecisionRegister.Parse(request, capture, DateTimeOffset.UnixEpoch);
        var document = page.Documents.Single();
        if (document.KararNo != "18-5-5" || document.DecisionDate.Length != 0 || document.Court.Length != 0 ||
            document.Details?["registerDate"] != "2023-01-12" || document.Details["recordPublisher"] != "European Data Protection Board" ||
            document.Details["competentCountry"] != "IE" || document.Details["publicationVersion"] != "redacted-public" ||
            !document.Details["relatedBoardDocumentUrl"].Contains("binding-decision-32022_en", StringComparison.Ordinal) ||
            !document.Details["additionalDocumentUrl1"].EndsWith("_fr.pdf", StringComparison.Ordinal) ||
            !document.Url.EndsWith("_en.pdf", StringComparison.Ordinal) || page.HasMore != true || page.TotalKnown ||
            EdpbNationalDecisionRegister.PageAddress(2).Query != "?page=1")
            throw new InvalidOperationException("The EDPB fixture conflates the national record, the register date, or the related Board decision.");
        if (EdpbNationalDecisionRegister.Parse(request with { Query = "18-5-55" }, capture, DateTimeOffset.UnixEpoch).Documents.Count != 0 ||
            EdpbNationalDecisionRegister.Parse(request with { Filters = new SearchFilters(To: "2023-01-11") }, capture, DateTimeOffset.UnixEpoch).Documents.Count != 0)
            throw new InvalidOperationException("EDPB inquiry numbers and registration date ranges must match precisely.");
        ExpectChanged(() => EdpbNationalDecisionRegister.Parse(request, Bytes("<main>Verification needed</main>"), DateTimeOffset.UnixEpoch));
        ExpectChanged(() => EdpbNationalDecisionRegister.Parse(request,
            Bytes(Encoding.UTF8.GetString(capture).Replace("file__title", "attachment-changed", StringComparison.Ordinal)), DateTimeOffset.UnixEpoch));
    }

    private static void ExpectChanged(Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == "source-changed") { return; }
        throw new InvalidOperationException("A changed EU register format escaped the controlled source error.");
    }

    private static byte[] Bytes(string html) => Encoding.UTF8.GetBytes(html);
}
