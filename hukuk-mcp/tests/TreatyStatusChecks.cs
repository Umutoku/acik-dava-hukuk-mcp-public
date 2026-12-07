using System.Text;
using AcikDava.HukukMcp;

internal static class TreatyStatusChecks
{
    private const string Hcch = """
        <link rel="canonical" href="https://www.hcch.net/en/instruments/conventions/status-table/?cid=24">
        <div id="maincontent">
        <h2>28: Convention of 25 October 1980 on the Civil Aspects of International Child Abduction</h2>
        <p>Entry into force: 1-XII-1983</p><p>Last update: 14-XI-2022 <br>Number of Contracting Parties: 103</p>
        <table class="tablesorter"><thead><tr>
        <th>Contracting Party</th><th title="Signature">S</th><th title="Ratification or Accession">R/A/S</th>
        <th>Type</th><th title="Entry into force">EIF</th><th>EXT</th><th>Auth</th><th>Res/D/N/DC</th>
        </tr></thead><tbody>
        <tr><td>Türkiye</td><td>21-I-1998</td><td>31-V-2000</td><td>R</td><td>1-VIII-2000</td><td></td><td>1</td>
        <td title="Reservations 26"><a href="/en/instruments/conventions/status-table/notifications/?csid=650&amp;disp=resdn">Res</a></td></tr>
        <tr><td>Thailand</td><td></td><td>14-VIII-2002</td><td><a href="/en/instruments/conventions/status-table/acceptances/?mid=101">A*</a></td>
        <td>1-XI-2002</td><td></td><td></td><td><a href="https://example.invalid/evil">Res</a></td></tr>
        </tbody></table></div>
        """;

    private const string Un = """
        <div id="headerbox"><div id="ctl_div3">STATUS AS AT : 30-11-2026 04:15:33 EDT</div>
        <div id="ctl_tcHead">CHAPTER IV</div><div id="ctl_tcTreaty">11. Convention on the Rights of the Child</div>
        <div id="ctl_rptEIF_ctl00_tcText">2 September 1990, in accordance with article 49(1).</div></div>
        <div id="participants"><table id="ctl_tblgrid">
        <tr class="thead-one"><td>Participant</td><td>Signature</td><td>Ratification, Acceptance(A), Accession(a), Succession(d)</td></tr>
        <tr><td><a href="#EndDec">Türkiye</a><sup>3</sup></td><td>14 Sep 1990</td><td>4 Apr 1995</td><td>30 Apr 1995</td></tr>
        <tr><td>Andorra</td><td></td><td>2 Oct 1995 a</td></tr>
        </table></div>
        <table id="ctl_dgDec"><tr><td>
        <div id="ctl00_source_dgDec_ctl71_divParticipant">Türkiye</div>
        <div id="ctl00_source_dgDec_ctl71_divText"><i>Reservation made upon signature and confirmed upon ratification:</i>
        DOCUMENT BODY SENTINEL</div></td></tr></table>
        """;

    internal static void Run()
    {
        var now = new DateTimeOffset(2026, 11, 30, 8, 4, 0, TimeSpan.Zero);
        var hcch = new TreatyStatusLocator(TreatyStatusSearchClient.HcchSource, "24", "TUR", HcchStatusRecords.Address("24"));
        var record = HcchStatusRecords.Read(Bytes(Hcch), hcch, now) ?? throw new Exception("HCCH row missing.");
        Require(record.EsasNo == "24" && record.DecisionDate == "2000-05-31" && record.Text.Length == 0, "HCCH metadata");
        Require(Field(record, "conventionNumber") == "28" && Field(record, "countryEntryIntoForce") == "2000-08-01" &&
            Field(record, "globalEntryIntoForce") == "1983-12-01" && Field(record, "notificationReferences") == "Reservations 26",
            "HCCH country dates and reservation");
        Require(Field(record, "notificationsUrl")?.EndsWith("?csid=650&disp=resdn", StringComparison.Ordinal) == true,
            "HCCH safe reservation address");
        var accession = HcchStatusRecords.Read(Bytes(Hcch), hcch with { Country = "Thailand" }, now)!;
        Require(Field(accession, "instrumentType") == "accession-requiring-acceptance" &&
            Field(accession, "accessionAcceptancesUrl") is not null && Field(accession, "notificationsUrl") is null,
            "HCCH bilateral scope and external link rejection");
        Require(HcchStatusRecords.Read(Bytes(Hcch), hcch with { Country = "Italy" }, now) is null, "HCCH missing country");
        Failure("source-changed", () => HcchStatusRecords.Read(Bytes(Hcch.Replace("cid=24", "cid=25", StringComparison.Ordinal)), hcch, now));

        var instrument = UnTreatyStatusRecords.Lookup("IV-11")!;
        var untc = new TreatyStatusLocator(TreatyStatusSearchClient.UnSource, instrument.Identity, "Turkey", instrument.Address);
        var row = UnTreatyStatusRecords.Read(Bytes(Un), untc, now) ?? throw new Exception("UN row missing.");
        Require(row.EsasNo == "IV-11" && row.DecisionDate == "1995-04-04" && row.Text.Length == 0, "UN metadata");
        Require(Field(row, "signatureDate") == "1990-09-14" && Field(row, "globalEntryIntoForce") == "1990-09-02" &&
            Field(row, "countryEntryIntoForce") is null && Field(row, "publishedNoteType") == "reservation",
            "UN distinct global effect and country deposit, reservation link only");
        Require(Field(row, "declarationsAndReservationsUrl")?.EndsWith("#ctl00_source_dgDec_ctl71_divParticipant", StringComparison.Ordinal) == true,
            "UN exact country reservation anchor");
        Require(Field(UnTreatyStatusRecords.Read(Bytes(Un), untc with { Country = "Andorra" }, now)!, "instrumentType") == "accession",
            "UN accession differs from ratification");
        Failure("source-changed", () => UnTreatyStatusRecords.Read(Bytes(Un.Replace("CHAPTER IV", "CHAPTER V", StringComparison.Ordinal)), untc, now));
        Failure("invalid-query", () => TreatyStatusSearchClient.Validate(hcch.Source, "https://example.invalid | TUR", 1, new()));
        Failure("invalid-query", () => TreatyStatusSearchClient.Validate(untc.Source, "V-91 | TUR", 1, new()));
        Failure("unsupported-filter", () => TreatyStatusSearchClient.Validate(untc.Source, "IV-11 | TUR", 2, new()));
        CheckIlo(now);
        IloTurkeyMinistryChecks.Run();
        Console.WriteLine("Treaty status OK · HCCH and UN official links · ILO registry and country identity · separate deposit and effective dates");
    }

    private static void CheckIlo(DateTimeOffset now)
    {
        const string html = """
            <table>
              <tr><td>Registration Number</td><td>881</td></tr>
              <tr><td>Title</td><td>Convention (No. 87) concerning freedom of association and protection of the right to organise</td></tr>
              <tr><td>Submitter</td><td>International Labour Organisation</td></tr>
              <tr><td>Depositary</td><td>Director-General of the International Labour Office</td></tr>
            </table>
            <table><thead><tr><th>Participant</th><th>Action</th><th>Date of Notification/Deposit</th><th>Date of Effect</th></tr></thead>
            <tbody><tr><td><a href="https://example.invalid">Turkey</a></td><td>Ratification</td><td>12/07/1993</td><td>12/07/1994</td></tr>
            <tr><td>Turkey</td><td>Declaration</td><td>01/05/2000</td><td>01/05/2000</td></tr></tbody></table>
            <p>BODY SENTINEL</p>
            """;
        var instrument = IloUnTreatyRecords.Lookup("C087")!;
        var locator = new TreatyStatusLocator(TreatyStatusSearchClient.IloRegistrationSource, instrument.Identity,
            "TUR", instrument.Address);
        var row = IloUnTreatyRecords.Read(Bytes(html), locator, now)!;
        Require(row.Url == instrument.Address.AbsoluteUri && row.DecisionDate == "1993-07-12" && row.Text.Length == 0 &&
            Field(row, "instrumentDateKind") == "notification-or-deposit" && Field(row, "unRegistrationNumber") == "881" &&
            Field(row, "countryEntryIntoForce") == "1994-07-12" && Field(row, "recordScope") == "historical-registration",
            "ILO registered date of notification/deposit and separate date of effect");
        Require(IloUnTreatyRecords.Read(Bytes(html), locator with { Country = "Andorra" }, now) is null, "ILO exact country");
        Failure("source-changed", () => IloUnTreatyRecords.Read(Bytes(html.Replace("881", "882", StringComparison.Ordinal)), locator, now));
        Failure("source-changed", () => IloUnTreatyRecords.Read(Bytes(html.Replace("12/07/1994", "12/07/1992", StringComparison.Ordinal)), locator, now));
        foreach (var code in new[] { "C029", "C058", "C059", "C087", "C098", "C100", "C105", "C111", "C138", "C155", "C182", "C187" })
            TreatyStatusSearchClient.Validate(locator.Source, code, 1, new());
        CheckIloDenunciation(now, locator);
        Failure("invalid-query", () => TreatyStatusSearchClient.Validate(locator.Source, "C097", 1, new()));
        Failure("invalid-query", () => TreatyStatusSearchClient.Validate(locator.Source, "C087 | TUR", 1, new()));
        Failure("unsupported-filter", () => TreatyStatusSearchClient.Validate(locator.Source, "C087", 2, new()));
    }

    private static void CheckIloDenunciation(DateTimeOffset now, TreatyStatusLocator originalLocator)
    {
        const string html = """
            <table>
              <tr><td>Registration Number</td><td>635</td></tr>
              <tr><td>Title</td><td>Convention (No. 58) fixing the minimum age for the admission of children to employment at sea (revised 1936), as modified by the Final Articles Revision Convention, 1946</td></tr>
              <tr><td>Submitter</td><td>International Labour Organisation</td></tr>
              <tr><td>Depositary</td><td>Director-General of the International Labour Office</td></tr>
            </table>
            <table><thead><tr><th>Participant</th><th>Action</th><th>Date of Notification/Deposit</th><th>Date of Effect</th></tr></thead>
            <tbody><tr><td>Poland</td><td>Denunciation</td><td>01/08/1991</td><td>01/08/1992</td></tr>
            <tr><td>Turkey</td><td>Ratification</td><td>29/09/1959</td><td>29/09/1960</td></tr>
            <tr><td>Turkey</td><td>Denunciation</td><td>30/10/1998</td><td>30/10/1999</td></tr></tbody></table>
            """;
        var source = originalLocator.Source;
        var ratification = IloUnTreatyRecords.Locate(source, "C058")!;
        var denunciation = IloUnTreatyRecords.Locate(source, "c058 | DENUNCIATION")!;
        Require(ratification.Address == denunciation.Address && denunciation.IloAction == IloTreatyAction.Denunciation,
            "ILO exact historical action selector on the same official source");
        var ratificationRow = IloUnTreatyRecords.Read(Bytes(html), ratification, now)!;
        var denunciationRow = IloUnTreatyRecords.Read(Bytes(html), denunciation, now)!;
        Require(ratificationRow.Id != denunciationRow.Id && denunciationRow.EsasNo == "C058" &&
            denunciationRow.DecisionDate == "1998-10-30" && denunciationRow.Text.Length == 0 &&
            Field(denunciationRow, "instrumentType") == "denunciation" &&
            Field(denunciationRow, "countryEntryIntoForce") is null &&
            Field(denunciationRow, "countryDenunciationEffectiveOn") == "1999-10-30" &&
            Field(denunciationRow, "recordScope") == "historical-registration",
            "ILO separate historical denunciation metadata");
        var withoutAction = html.Replace("<td>Turkey</td><td>Denunciation</td>", "<td>Spain</td><td>Denunciation</td>", StringComparison.Ordinal);
        Require(IloUnTreatyRecords.Read(Bytes(withoutAction), denunciation, now) is null, "ILO never infers absence of a historical action");
        Failure("source-changed", () => IloUnTreatyRecords.Read(Bytes(html.Replace("Poland", "Turkey", StringComparison.Ordinal)), denunciation, now));
        Failure("source-changed", () => IloUnTreatyRecords.Read(Bytes(html.Replace("30/10/1999", "30/10/1990", StringComparison.Ordinal)), denunciation, now));
        TreatyStatusSearchClient.Validate(source, "C059 | denunciation", 1, new());
        Failure("invalid-query", () => TreatyStatusSearchClient.Validate(source, "C087 | denunciation", 1, new()));
        Failure("invalid-query", () => TreatyStatusSearchClient.Validate(source, "C058 | https://example.invalid", 1, new()));
    }

    private static string? Field(SearchDocument row, string key) => row.Details?.GetValueOrDefault(key);
    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static void Failure(string code, Action operation)
    {
        try { operation(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new Exception($"Expected treaty status error {code}.");
    }

    private static void Require(bool condition, string scenario)
    {
        if (!condition) throw new Exception($"Treaty status fixture failed: {scenario}.");
    }
}
