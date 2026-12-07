using System.Text;
using AcikDava.HukukMcp;

internal static class OhchrJurisChecks
{
    internal static void Run()
    {
        var locator = OhchrJurisRecords.Locator.Parse("3761 | CCPR/C/136/D/3730/2020");
        if (locator.Address.AbsoluteUri != "https://juris.ohchr.org/casedetails/3761/en-US" ||
            OhchrJurisRecords.Locator.Parse(locator.Address.AbsoluteUri).RecordId != "3761")
            throw new InvalidOperationException("OHCHR host or case path changed.");
        foreach (var query in new[] { "3730/2020", "https://example.invalid/casedetails/3761/en-US",
                     "https://juris.ohchr.org/casedetails/en-US", "https://juris.ohchr.org/casedetails/3761/en-US?other=1",
                     "3761|", "3761|CCPR/C/136/D/3730/2020|CAT", "3761/../1" })
            Reject(() => OhchrJurisRecords.Locator.Parse(query), "invalid-query");
        Reject(() => OhchrJurisSearchClient.Validate(OhchrJurisSearchClient.Source, "3761", 2, new()), "unsupported-filter");

        var body = Page("CCPR/C/136/D/3730/2020", "3730/2020", "136", "Decision on merits", "Türkiye", "25 Oct 2022");
        var record = Read(body, locator);
        if (record.Id != "ohchr-juris:3761" || record.Title != "CCPR/C/136/D/3730/2020" || record.EsasNo != record.Title ||
            record.DecisionDate != "2022-10-25" || record.Court != "CCPR" || record.KararNo != "3730/2020" ||
            record.Text.Length != 0 || record.Details is not { } fields || fields["country"] != "Türkiye" ||
            fields["countryCode"] != "TUR" || fields["decisionType"] != "Decision on merits" ||
            fields.Values.Any(value => value.Contains("Sensitive", StringComparison.Ordinal)))
            throw new InvalidOperationException("OHCHR public decision facts or minimization failed.");

        var crc = Read(Page("CRC/C/88/D/108/2019", "108/2019", "88", "Inadmissibility decision", "Türkiye", "22 Sep 2021"),
            OhchrJurisRecords.Locator.Parse("2956"));
        if (crc.Details!["decisionType"] != "Inadmissibility decision" || crc.Court != "CRC")
            throw new InvalidOperationException("OHCHR inadmissibility classification failed.");

        var zeroPadded = Read(Page("CRC/C/86/D/82/2019", "082/2019", "86", "Discontinuance decision", "Germany", "04 Feb 2021"),
            OhchrJurisRecords.Locator.Parse("2949"));
        if (zeroPadded.KararNo != "082/2019" || zeroPadded.DecisionDate != "2021-02-04" ||
            zeroPadded.Details!.ContainsKey("countryCode"))
            throw new InvalidOperationException("OHCHR number padding or country code handling failed.");

        var cat = Read(Page("CAT/C/44/D/356-357/2008", "356/2008, 357/2008", "44", "Decision on merits",
            "Switzerland,Türkiye", "06 May 2010"), OhchrJurisRecords.Locator.Parse("66"));
        if (cat.KararNo != "356/2008, 357/2008" || cat.Details!["country"] != "Switzerland,Türkiye" ||
            cat.Details.ContainsKey("countryCode"))
            throw new InvalidOperationException("OHCHR joined communications or joint country handling failed.");

        Reject(() => Read(body.Replace(">3730/2020<", ">3731/2020<", StringComparison.Ordinal), locator), "source-changed");
        Reject(() => Read(body.Replace(">136<", ">137<", StringComparison.Ordinal), locator), "source-changed");
        Reject(() => Read(body.Replace(">25 Oct 2022<", ">2022-10-25<", StringComparison.Ordinal), locator), "source-changed");
        Reject(() => Read(body, OhchrJurisRecords.Locator.Parse("3761 | CCPR/C/136/D/3731/2020")), "source-changed");
        Reject(() => Read("<title>Jurisprudence Database</title>", locator), "source-changed");
        Console.WriteLine("OHCHR jurisprudence OK · exact source record, decision fields, grouped communications and public facts only");
    }

    private static SearchDocument Read(string body, OhchrJurisRecords.Locator locator) =>
        OhchrJurisRecords.Read(Encoding.UTF8.GetBytes(body), locator, DateTimeOffset.UnixEpoch);

    private static string Page(string symbol, string communication, string session, string decisionType, string country, string date) =>
        $"""
        <article>
          <div><h1>Sensitive fictional title</h1><p class="un-style-detail-symbol"><strong>{symbol}</strong></p></div>
          <div><p class="un-style-detail-label">Communication number(s):</p><p>{communication}</p></div>
          <div><p class="un-style-detail-label">Author:</p><p>Sensitive fictional author</p></div>
          <div><p class="un-style-detail-label">Type of decision:</p><p>{decisionType}</p></div>
          <div><p class="un-style-detail-label py-1">Session No</p><p>{session}</p></div>
          <div><p class="un-style-detail-label py-1">Country<img src="assets/img/flags/TUR.gif" alt="Türkiye"></p><p>{country}</p></div>
          <div><p class="un-style-detail-label py-1">Date of decision</p><p>{date}</p></div>
        </article>
        """;

    private static void Reject(Action action, string code)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected OHCHR provider failure {code}.");
    }
}
