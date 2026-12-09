using System.Net;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class InstitutionChecks
{
    internal static async Task Run(string directory, ManualClock clock)
    {
        const string id = "1633975";
        var source = InstitutionRequest.Approval(JsonSerializer.SerializeToElement(new { source = "dergipark", identifier = id }));
        var handler = new StubHandler(message =>
        {
            if (message.Method != HttpMethod.Get || message.RequestUri?.IdnHost != "dergipark.org.tr")
                throw new Exception("Unexpected institution destination.");
            const string xml = """
                <OAI-PMH xmlns="http://www.openarchives.org/OAI/2.0/" xmlns:oai_dc="http://www.openarchives.org/OAI/2.0/oai_dc/" xmlns:dc="http://purl.org/dc/elements/1.1/">
                  <GetRecord><record><header><identifier>oai:dergipark.org.tr:record/1633975</identifier></header>
                  <metadata><oai_dc:dc><dc:title>Sentetik başlık</dc:title><dc:date>2025-06-11</dc:date><dc:language>tr</dc:language>
                    <dc:type>info:eu-repo/semantics/article</dc:type><dc:identifier>https://dergipark.org.tr/en/pub/auhfd/article/1633975</dc:identifier>
                    <dc:description>Çıktıya girmemesi gereken işaret</dc:description>
                  </oai_dc:dc></metadata></record></GetRecord>
                </OAI-PMH>
                """;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(xml, Encoding.UTF8, "text/xml") };
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(directory, clock), clock);
        var cache = new PublicCacheStore(Path.Combine(directory, "metadata"));
        var reader = new InstitutionReader(transport, clock, [source], cache);
        try
        {
            await reader.Run(source with { Identifier = "1" }, CancellationToken.None);
            throw new Exception("Unapproved identifier reached the network.");
        }
        catch (ResearchFailure error) when (error.Code == "needs-review" && handler.Calls == 0) { }

        var first = await reader.Run(source, CancellationToken.None);
        var repeat = await reader.Run(source, CancellationToken.None);
        if (!first.NetworkUsed || repeat.NetworkUsed || first.Sha256 != repeat.Sha256 ||
            first.Document.Number != id || first.Document.Preview.Length != 0 || handler.Calls != 1)
            throw new Exception("Institution grant, output or cache failed.");
        var cached = cache.List("sentetik", CancellationToken.None).Records.Single();
        if (cached.Id != "dergipark:" + id || cached.Sha256 != first.Sha256 ||
            cached.Url != first.Document.SourceUrl)
            throw new Exception("Approved institution metadata was not preserved in the local cache.");
        await cache.Observe([cached with { Title = "Eski künye", RetrievedAt = cached.RetrievedAt.AddDays(-1) },
            cached with { Sha256 = "", RetrievedAt = cached.RetrievedAt.AddDays(1) },
            cached with { Id = "outside-source", Url = "https://example.invalid/dummy" }], CancellationToken.None);
        if (cache.List("", CancellationToken.None).Records.Single() != cached)
            throw new Exception("An old or weaker record replaced a stronger cache observation, or an unknown URL was stored.");

        foreach (var pair in new[] {
            ("eurlex", "32016R0679"), ("infocuria", "C-311/18"), ("hudoc-metadata", "43835/11 ENG"),
            ("hudoc", "001-145466"), ("kvkk", "7595/2022-1358"),
            ("competition", "86b560e4-d81c-405e-aedb-e61ce96b40f1"), ("tcmb-rates", "2024-06-28 USD"),
            ("tbmm", "f72877bd-e416-037b-e050-007f01005610")
        })
        {
            var url = OfficialInstitutionAddresses.OfficialPublicUrl(pair.Item1, pair.Item2);
            if (!OfficialInstitutionAddresses.OfficialPublicRequest(new Uri(url)))
                throw new Exception("Institution address was not allowlisted.");
        }

        if (OfficialInstitutionAddresses.OfficialPublicRequest(new Uri("https://www.tbmm.gov.tr/")) ||
            PublicationRecords.TcmbUrl("2024-06-31 USD") is not null)
            throw new Exception("Unscoped institution address was accepted.");
        const string rateXml = """
            <Tarih_Date Tarih="28.06.2024"><Currency CurrencyCode="USD"><Unit>1</Unit>
            <ForexBuying>32.10</ForexBuying><ForexSelling>32.20</ForexSelling></Currency></Tarih_Date>
            """;
        var rate = PublicationRecords.ReadRate(
            Encoding.UTF8.GetBytes(rateXml), "2024-06-28 USD", PublicationRecords.TcmbUrl("2024-06-28 USD")!);
        if (rate.Date != "2024-06-28" || rate.Number != "USD" || rate.Details?["forexSelling"] != "32.20")
            throw new Exception("TCMB identity or amount verification failed.");
        var receipt = new OfficialPublicReadResult(PublicationRecords.TcmbUrl("2024-06-28 USD")!, first.Sha256, first.RetrievedAt, rate, false);
        var nextDay = receipt with { Url = PublicationRecords.TcmbUrl("2024-06-29 USD")!, Document = rate with
            { Date = "2024-06-29", SourceUrl = PublicationRecords.TcmbUrl("2024-06-29 USD") } };
        await cache.Observe(PublicCacheRecord.From(new("tcmb-rates", "2024-06-28 USD"), receipt)
            .Concat(PublicCacheRecord.From(new("tcmb-rates", "2024-06-29 USD"), nextDay)), CancellationToken.None);
        if (cache.List("tcmb", CancellationToken.None).Records.Length != 2)
            throw new Exception("Daily observations for one currency were merged.");
        await CheckDecisionCopy(Path.Combine(directory, "kik"));
        InstitutionHandoffChecks.Run();
        Console.WriteLine("Institutions OK · exact identifier approval · bounded output · replay cache · fixed official routes");
    }

    private static async Task CheckDecisionCopy(string directory)
    {
        var token = CancellationToken.None;
        var id = new string('a', ProcurementSources.DecisionCopyIdLength);
        var nextId = new string('b', ProcurementSources.DecisionCopyIdLength);
        var unavailableId = new string('d', ProcurementSources.DecisionCopyIdLength);
        var exchange = new InstitutionRequest("tcmb-rates", "2024-06-28 USD");
        var source = InstitutionRequest.Approval(JsonSerializer.SerializeToElement(
            new { source = ProcurementSources.DecisionCopy, identifier = id.ToUpperInvariant() }));
        if (source.Identifier != id ||
            OfficialInstitutionAddresses.OfficialPublicRequest(new Uri(ProcurementSources.DecisionCopyUrl + id + "&extra=1")) ||
            OfficialInstitutionAddresses.OfficialPublicRequest(new Uri(ProcurementSources.DecisionCopyUrl + id + "#fragment")))
            throw new Exception("The decision copy URL was not restricted to the approved document identifier.");

        CheckReportedOkas();
        CheckTenderReference();

        var clock = new ManualClock();
        var handler = new StubHandler(message =>
        {
            var url = message.RequestUri?.AbsoluteUri;
            if (message.Method != HttpMethod.Get)
                throw new Exception("Unexpected public decision copy destination.");
            if (url == PublicationRecords.TcmbUrl(exchange.Identifier))
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""
                        <Tarih_Date Tarih="28.06.2024"><Currency CurrencyCode="USD">
                        <Unit>1</Unit><ForexBuying>32.10</ForexBuying><ForexSelling>32.20</ForexSelling>
                        </Currency></Tarih_Date>
                        """, Encoding.UTF8, "text/xml")
                };
            if (url == ProcurementSources.DecisionCopyUrl + unavailableId)
                throw new HttpRequestException("Synthetic source connection failure.");
            if (url != ProcurementSources.DecisionCopyUrl + id && url != ProcurementSources.DecisionCopyUrl + nextId)
                throw new Exception("Unexpected public decision copy destination.");
            const string html = """
                <p>KAMU İHALE KURULU KARARI</p>
                <table><tr><td>Karar No</td><td>:</td><td>2026/UM.IV-2866</td></tr>
                <tr><td>Karar Tarihi :</td><td>18.11.2026</td></tr></table>
                <p>BAŞVURU SAHİBİ: Sentetik kişi</p>
                <p>BAŞVURUYA KONU İHALE: 2026/1621650</p>
                <p>KARAR: Sentetik yayımlanmış karar metni.</p><script>EXCLUDE_SCRIPT</script>
                """;
            var payload = message.RequestUri!.AbsoluteUri.EndsWith(id, StringComparison.Ordinal) ? html : "<p>Beklenmeyen sayfa.</p>";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, ProcurementSources.Html)
            };
        });
        using var http = new HttpClient(handler);
        var budget = new RequestBudget(directory, clock);
        var transport = new OfficialTransport(http, budget, clock);
        var changed = source with { Identifier = nextId };
        var unavailable = source with { Identifier = unavailableId };
        var reader = new InstitutionReader(transport, clock, [source, changed, unavailable, exchange]);
        using (budget.Acquire(ProcurementSources.ArchiveHost)) { }
        await ExpectFailure(source, "rate-limited", 0);
        var interval = RequestBudget.IntervalFor(ProcurementSources.ArchiveHost);
        clock.Now += interval;
        await ExpectFailure(source with { Identifier = new string('c', ProcurementSources.DecisionCopyIdLength) }, "needs-review", 0);
        var first = await reader.Run(source, token);
        if (!first.NetworkUsed || first.Document.Number != "2026/UM.IV-2866" || first.Document.Date != "2026-11-18" ||
            first.Document.Details?["ikn"] != "2026/1621650" || handler.Calls != 1 ||
            !first.Document.Preview.Contains("Sentetik yayımlanmış karar metni.", StringComparison.Ordinal) ||
            first.Document.Preview.Contains("EXCLUDE_SCRIPT", StringComparison.Ordinal))
            throw new Exception("The public decision copy did not preserve verified metadata and sanitized text.");

        clock.Now += interval;
        await ExpectFailure(changed, "source-changed", 2);
        var repeat = await reader.Run(source, token);
        if (repeat.NetworkUsed || repeat.Sha256 != first.Sha256 || handler.Calls != 2)
            throw new Exception("An upstream format failure interrupted the institution reader or polluted its cache.");
        clock.Now += interval;
        await ExpectFailure(unavailable, "unavailable", 3);
        var other = await reader.Run(exchange, token);
        if (!other.NetworkUsed || other.Document.Number != "USD" || handler.Calls != 4)
            throw new Exception("Another institution could not read after EKAP failed.");

        async Task ExpectFailure(InstitutionRequest input, string code, int calls)
        {
            try
            {
                await reader.Run(input, token);
                throw new Exception($"Expected {code}.");
            }
            catch (ResearchFailure error) when (error.Code == code && handler.Calls == calls) { }
        }
    }

    private static void CheckTenderReference()
    {
        const string published = "<p>BAŞVURUYA KONU İHALE : 2017/413645</p>";
        const string conflict = "<p>BAŞVURUYA KONU İHALE : 2017/413646</p>";
        var result = Read(published + published);
        if (result.NextAction is not { } action || SearchRequest.Parse(action.Arguments).Query != "edevlet: 2017/413645" ||
            Read(published + conflict).NextAction is not null)
            throw new InvalidOperationException("A public decision must hand off only an unambiguous stated IKN.");

        static OfficialPublicDocument Read(string references)
        {
            const string header = "<p>KAMU İHALE KURULU KARARI Karar No: 2017/UM.II-2703 Karar Tarihi: 04.10.2017</p>";
            const string applicant = "<p>BAŞVURU SAHİBİ : Örnek başvuru</p>";
            const string decision = "<p>KARAR: Örnek hüküm.</p>";
            return ProcurementDecisionCopyReader.Read(Encoding.UTF8.GetBytes(header + applicant + references + decision),
                ProcurementSources.DecisionCopyUrl + new string('a', ProcurementSources.DecisionCopyIdLength), CancellationToken.None);
        }
    }

    private static void CheckReportedOkas()
    {
        const string introduction = "<p>KAMU İHALE KURULU KARARI Karar No: 2017/UM.II-2703 Karar Tarihi: 04.10.2017</p><p>KARAR:</p>";
        const string okas = "<p>İdare tarafından OKAS kodunun 31000000 ve OKAS açıklamasının “Elektrikli makine; aydınlatma” olarak belirtildiği anlaşıldı.</p>";
        const string competing = "<p>İdare tarafından OKAS kodunun 349226000 ve OKAS açıklamasının “Otopark kontrol ekipmanları” olarak belirtildiği anlaşıldı.</p>";
        const string allegation = "<p>Başvuran OKAS kodunun 349226000 ve OKAS açıklamasının “Otopark kontrol ekipmanları” olduğunu ileri sürdü.</p>";

        var single = Read(allegation + okas + okas);
        if (single.Details?.GetValueOrDefault("reportedOkasCode") != "31000000" ||
            single.Details?.GetValueOrDefault("reportedOkasDescription") != "Elektrikli makine; aydınlatma" ||
            Read(allegation).Details is not null || Read(okas + competing).Details is not null)
            throw new Exception("A reported OKAS selection must be exact and unambiguous in the contracting authority wording.");

        static OfficialPublicDocument Read(string body) => ProcurementDecisionCopyReader.Read(Encoding.UTF8.GetBytes(introduction + body),
            ProcurementSources.DecisionCopyUrl + new string('a', ProcurementSources.DecisionCopyIdLength), CancellationToken.None);
    }
}
