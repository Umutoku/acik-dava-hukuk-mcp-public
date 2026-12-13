using System.Net;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class DecisionReadChecks
{
    internal static async Task Run(string directory, ManualClock clock)
    {
        const string id = "bedesten:123";
        var bytes = Encoding.UTF8.GetBytes(
            "<p>" + new string('a', 19_999) + "😀Son paragraf.</p>" +
            "<p>vatandas.uyap.gov.tr adresinden ORNEK ile erişebilirsiniz.</p>" +
            "<script>test-script</script>");
        var handler = new StubHandler(request =>
        {
            var json = request.RequestUri?.AbsolutePath switch
            {
                "/emsal-karar/searchDocuments" => """
                    {"data":{"total":1,"emsalKararList":[
                      {"documentId":"123","itemType":{"name":"YARGITAYKARARI"},"birimAdi":"3. Hukuk Dairesi"}
                    ]}}
                    """,
                "/emsal-karar/getDocumentContent" => JsonSerializer.Serialize(new
                {
                    data = new { content = Convert.ToBase64String(bytes), mimeType = "text/html", version = 2 }
                }),
                _ => throw new InvalidOperationException("Unexpected test request.")
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(directory, clock), clock);
        var request = new SearchRequest("yargitay", "genel sorgu", 1, new());
        var search = new PublicSearch(new OfficialSearchClient(transport, clock), [request], clock);
        var official = new OfficialDecisionClient(transport, clock);
        var reader = new PublicDecisionReader(official, search, [id]);
        var noApproval = new PublicDecisionReader(official, search, []);
        await ExpectFailure(reader, new(id, 0), "needs-review");
        await search.Run(request, CancellationToken.None);
        await ExpectFailure(noApproval, new(id, 0), "needs-review");
        await ExpectFailure(reader, new(id, 1), "invalid-parameters");
        await ExpectFailure(reader, new(id, 0), "rate-limited");
        if (handler.Calls != 1) throw new Exception("Denied read used HTTP.");

        clock.Now += RequestBudget.MinimumInterval;
        var first = await Call(reader, new(id, 0));
        var offset = first.GetProperty("nextOffset").GetInt32();
        if (offset != 19_999 || first.GetProperty("text").GetString()?.Length != offset)
            throw new Exception("Page boundary split a surrogate pair.");
        var second = await Call(reader, new(id, offset));
        var original = search.FindExposedDecision(id)!;
        if (search.ReadPassage(original) is null ||
            search.ReadPassage(original with { KararNo = "2026/123" }) is not null ||
            first.GetProperty("citationVerifyArguments").ValueKind != JsonValueKind.Null ||
            first.GetProperty("citationIssue").ValueKind != JsonValueKind.String)
            throw new Exception("Incomplete decision metadata or changed snapshot leaked evidence.");
        var text = second.GetProperty("text").GetString();
        if (text != "😀Son paragraf." || second.GetProperty("nextOffset").ValueKind != JsonValueKind.Null ||
            second.GetProperty("source").GetProperty("version").GetInt32() != 2)
        {
            throw new Exception("Unexpected page or footer disclosure.");
        }

        await ExpectFailure(reader, new(id, 20_000), "invalid-parameters");
        if (handler.Calls != 2) throw new Exception("Continuation used HTTP.");
        Console.WriteLine("Read OK · search and exact approval · shared host limit · paging · HTML and footer exclusion");

        await CourtDecisionIdentity(directory, clock);
        await ApprovedBedestenReference(directory, clock);
    }

    private static async Task ApprovedBedestenReference(string directory, ManualClock clock)
    {
        const string id = "bedesten:123";
        const string date = "2024-11-28";
        const string approvalJson = """
            {"id":"bedesten:123","court":"3. Hukuk Dairesi","esasNo":"2024/257","kararNo":"2024/3926","date":"2024-11-28"}
            """;
        var path = Path.Combine(directory, "bedesten-reference");
        var options = ResearchMcpOptions.Parse(["--state-directory", path, BedestenReferenceApproval.Flag, approvalJson]);
        var approval = options.BedestenReferences.Single();
        var handler = new StubHandler(request =>
        {
            var address = request.RequestUri!;
            if (address.Host != OfficialBudgetHosts.Bedesten || address.AbsolutePath != "/emsal-karar/getDocumentContent")
                throw new Exception("The direct reference used a route outside Bedesten.");

            const string text = """
                <p>3. Hukuk Dairesi&nbsp;&nbsp; 2024/257 E. , 2024/3926 K.</p>
                <div>"İçtihat Metni"</div><p>Kira bedelinin tespiti konusundaki temyiz istemi incelendi.</p>
                <p>28.11.2024 tarihinde oy birliğiyle karar verildi.</p>
                """;
            var payload = JsonSerializer.Serialize(new
            {
                data = new { content = Convert.ToBase64String(Encoding.UTF8.GetBytes(text)), mimeType = "text/html" }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(path, clock), clock);
        var official = new OfficialDecisionClient(transport, clock);
        var search = new PublicSearch(new OfficialSearchClient(transport, clock), [], clock);
        var reader = new PublicDecisionReader(official, search, [], approvedReferences: [approval]);
        await ExpectFailure(reader, new("bedesten:124", 0), "needs-review");
        await ExpectFailure(reader, new(id, 1), "invalid-parameters");
        if (handler.Calls != 0) throw new Exception("Out-of-scope reference dispatched a request.");

        var first = await Call(reader, new(id, 0));
        var same = await Call(reader, new(id, 0));
        if (handler.Calls != 1 || first.GetRawText() != same.GetRawText() ||
            first.GetProperty("source").GetProperty("url").GetString() != BedestenSource.DecisionPortal + "123" ||
            first.GetProperty("citationVerifyArguments").GetProperty("claims")[0].GetProperty("date").GetString() != date)
            throw new Exception("Approved reference did not return anchored court and citation evidence.");

        var claim = CitationRequest.Parse(first.GetProperty("citationVerifyArguments")).Claims.Single();
        var verifier = new PublicCitationVerifier(null, reader, null, clock);
        var result = JsonSerializer.SerializeToElement(await verifier.Run(new([claim,
            claim with { Key = "wrong", KararNo = "2999/999999" }]), CancellationToken.None),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("checks");
        if (result[0].GetProperty("status").GetString() != "verified" ||
            result[1].GetProperty("status").GetString() != "conflict" ||
            result[1].GetProperty("fields")[0].GetString() != "kararNo" || handler.Calls != 1)
            throw new Exception("Decision citation verification failed or used extra HTTP.");
        var document = await reader.ReadDocument(new(id, 0), CancellationToken.None);
        if (DecisionCitationHandoff.Build(document with { DecisionDate = "21.09.6006" }).Issue != ResearchMessages.DecisionDateInvalid ||
            DecisionCitationHandoff.Build(document with { State = "partial" }).Issue != ResearchMessages.DecisionTextPartial ||
            DecisionCitationHandoff.Build(document with { KararNo = "" }).Issue != ResearchMessages.DecisionCitationMissing ||
            DecisionCitationHandoff.Build(document with { Id = "bedesten:11111111111" }).Arguments is not null)
            throw new Exception("Invalid date, partial text or missing citation was accepted.");

        clock.Now += RequestBudget.MinimumInterval;
        var wrongDate = new PublicDecisionReader(official, search, [], approvedReferences:
            [approval with { Date = "2024-11-29" }, approval with { Id = "bedesten:124" }]);
        await ExpectFailure(wrongDate, new(id, 0), "identity-unverified");
        await ExpectFailure(wrongDate, new(id, 0), "needs-review");
        if (handler.Calls != 2) throw new Exception("A failed decision identity was cached or its approval was reused.");
        clock.Now += RequestBudget.MinimumInterval;
        await ExpectFailure(wrongDate, new("bedesten:125", 0), "needs-review");
        var next = await Call(wrongDate, new("bedesten:124", 0));
        if (handler.Calls != 3 || next.GetProperty("source").GetProperty("id").GetString() != "bedesten:124")
            throw new Exception("An identity failure prevented an independently approved decision read.");
        Console.WriteLine("Bedesten reference OK · exact local scope, official heading and date, bounded transport, verified citation handoff");
    }

    private static async Task<JsonElement> Call(PublicDecisionReader reader, DecisionReadRequest request) =>
        JsonSerializer.SerializeToElement(await reader.Run(request, CancellationToken.None), new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static async Task ExpectFailure(PublicDecisionReader reader, DecisionReadRequest request, string code)
    {
        try
        {
            await reader.Run(request, CancellationToken.None);
        }
        catch (ResearchFailure error) when (error.Code == code)
        {
            return;
        }

        throw new Exception("Expected " + code);
    }

    private static async Task CourtDecisionIdentity(string directory, ManualClock clock)
    {
        const string selected = "739058f4-83be-4ca3-968f-a6b3b4906634";
        const string court = "3. Hukuk Dairesi";
        const string date = "2024-03-12";
        const string text = "<p>Bu kararın denetim için hazırlanmış gövde metnidir.</p><script>test-secret</script>";
        var wrongNumber = true;
        var privateApplication = true;
        var handler = new StubHandler(request =>
        {
            clock.Now += RequestBudget.IntervalFor(request.RequestUri!.Host);
            object payload = request.RequestUri?.AbsolutePath switch
            {
                "/api/kararlar/karar/" + selected => new
                {
                    id = selected, dosyaYil = 2023, dosyaSira = 9, kararYil = 2024, kararSira = wrongNumber ? 2 : 3,
                    daireAdi = court, kararTarihi = date, kvtcontent = text
                },
                "/api/core/public/search" => new
                {
                    data = new[]
                    {
                        new { id = selected, kararTipi = CourtDecisionSources.IndividualKind, kararTarihi = date,
                            kararVerenBirimLabel = "Birinci Bölüm", basvuruNo = "2023/9", gizlilik = privateApplication, icerik = text }
                    }
                },
                _ => throw new Exception("Unexpected official decision route.")
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(directory, clock), clock);
        var reader = new OfficialDecisionClient(transport, clock);
        var yargitay = new SearchDocument(
            "yargitay-portal:" + selected, "yargitay-portal", "Sentetik", CourtDecisionSources.YargitayPortal + selected,
            court, "2023/9", "2024/3", "12.03.2024", clock.GetUtcNow());
        var aym = new SearchDocument("aym-individual:" + selected, "aym-individual", "Sentetik",
            AymDecisionReader.Link(CourtDecisionSources.IndividualKind, Guid.Parse(selected)), "Birinci Bölüm", "",
            "2023/9", date, clock.GetUtcNow());
        await Reject(yargitay, "identity-unverified");
        await Reject(aym, "blocked");
        wrongNumber = privateApplication = false;
        foreach (var source in new[] { yargitay, aym })
        {
            var verified = await reader.Read(source, () => { }, CancellationToken.None);
            if (verified.State != "text" || verified.Sha256.Length != 64 ||
                verified.Text.Contains("test-secret", StringComparison.Ordinal))
                throw new Exception("Verified decision did not expose bounded sanitized evidence.");
        }

        var council = yargitay with
        {
            Source = "danistay-portal", Id = "danistay-portal:123",
            Court = "Dava Daireleri Kurulu",
            Text = "T.C. Danıştay\nDava Daireleri Kurulu\nEsas No: 2023 / 9\nKarar No: 2024/3\nKarar Tarihi: 12/03/2024"
        };
        BedestenDecisionEvidence.Verify(council);
        BedestenDecisionEvidence.Verify(council with
        {
            Text = "T.C. Danıştay\nDava Daireleri Kurulu\nEsas No: 2023/9\nKarar No: 2024/3\n" +
                new string('a', 2500) + "\nİşbu karar, 12/03/2024 tarihinde kesin olarak oybirliğiyle karar verildi."
        });
        try
        {
            BedestenDecisionEvidence.Verify(council with { KararNo = "2024/30" });
            throw new Exception("Wrong document citation accepted.");
        }
        catch (ResearchFailure failure) when (failure.Code == "identity-unverified")
        {
        }
        try
        {
            BedestenDecisionEvidence.Verify(council with
            {
                Text = "Esas No: 2023/10\nKarar No: 2024/12\n" + council.Text
            });
            throw new Exception("A citation in a conflicting decision was accepted.");
        }
        catch (ResearchFailure failure) when (failure.Code == "identity-unverified")
        {
        }

        const string regionalCourt = "Diyarbakır Bölge Adliye Mahkemesi 10. Hukuk Dairesi";
        const string regionalHeader = "T.C.\nDİYARBAKIR\nBÖLGE ADLİYE MAHKEMESİ\n10. HUKUK DAİRESİ\n";
        const string fileNumber = "DOSYA NO\t: 2023/9";
        var emsal = council with
        {
            Source = CourtDecisionSources.UyapPrecedent, Id = "uyap-emsal:123", Court = regionalCourt,
            Text = regionalHeader + fileNumber + "\nKARAR NO: 2024/3\nKARAR TARİHİ: 12/03/2024\n"
        };
        BedestenDecisionEvidence.Verify(emsal);
        RejectEvidence(emsal with { Source = CourtDecisionSources.CouncilOfState });
        RejectEvidence(emsal with { Court = "Ankara Bölge Adliye Mahkemesi 10. Hukuk Dairesi" });
        RejectEvidence(emsal with { Text = emsal.Text + "Esas No: 2023/10" });
        RejectEvidence(emsal with { Text = regionalHeader + "DOSYA NO: …\n" + emsal.Text });
        RejectEvidence(emsal with { Text = emsal.Text.Replace(fileNumber, "İlgili dosya no: 2023/9", StringComparison.Ordinal) });
        RejectEvidence(emsal with { Text = emsal.Text.Replace("2024/3", "2024/30", StringComparison.Ordinal) });
        RejectEvidence(emsal with { Text = emsal.Text.Replace("12/03/2024", "13/03/2024", StringComparison.Ordinal) });
        Console.WriteLine("Court decision identity OK · conflicting Yargıtay number · restricted AYM · exact Bedesten and Emsal identities");

        static void RejectEvidence(SearchDocument source)
        {
            try { BedestenDecisionEvidence.Verify(source); }
            catch (ResearchFailure failure) when (failure.Code == "identity-unverified") { return; }
            throw new InvalidOperationException("Unverified regional docket was accepted.");
        }

        async Task Reject(SearchDocument source, string expected)
        {
            try
            {
                await reader.Read(source, () => { }, CancellationToken.None);
            }
            catch (ResearchFailure failure) when (failure.Code == expected)
            {
                return;
            }
            throw new Exception("Expected " + expected);
        }
    }
}
