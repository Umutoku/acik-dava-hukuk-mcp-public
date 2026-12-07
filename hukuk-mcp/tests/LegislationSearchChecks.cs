using System.Net;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class LegislationSearchChecks
{
    internal static async Task Run(string directory, ManualClock clock)
    {
        const string term = "temerrüt faizi";
        var seen = new List<(string Form, string Subtype, string Field)>();
        var handler = new StubHandler(message =>
        {
            if (message.Method != HttpMethod.Post ||
                message.RequestUri?.AbsoluteUri != "https://www.mevzuat.gov.tr/Anasayfa/MevzuatDatatable")
                throw new Exception("Unexpected legislation target.");

            using var payload = JsonDocument.Parse(message.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            var fields = payload.RootElement.GetProperty("parameters");
            var signature = (fields.GetProperty("MevzuatTur").GetString()!,
                fields.GetProperty("YonetmelikMevzuatTur").GetString()!,
                fields.GetProperty("AranacakYer").GetString()!);
            if (fields.GetProperty("AranacakIfade").GetString() != term)
                throw new Exception("Invalid search term.");
            seen.Add(signature);
            var type = signature.Item1 == "Kanun" ? 1 : 8;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    recordsFiltered = 1,
                    data = new[] { new { mevzuatNo = type == 1 ? 101 : 200712937, mevzuatTertip = 5, mevzuatTur = type, mevAdi = "Örnek düzenleme" } }
                }), Encoding.UTF8, "application/json")
            };
        });
        using var http = new HttpClient(handler);
        var transport = new OfficialTransport(http, new RequestBudget(directory, clock), clock);
        var first = new SearchRequest("kanun", term, 1, new(SearchIn: "content"));
        var second = first with { Filters = new(SearchIn: "content", LegislationType: "universite-yonetmeligi") };
        var third = first with { Filters = new() };
        var wrongCategory = first with { Filters = new(SearchIn: "content", LegislationType: "teblig") };
        var search = new PublicSearch(new OfficialSearchClient(transport, clock), [first, second, third, wrongCategory], clock);
        var law = await Capture(first);
        clock.Now += RequestBudget.MinimumInterval;
        var regulation = await Capture(second);
        clock.Now += RequestBudget.MinimumInterval;
        var title = await Capture(third);
        var repeat = await Capture(first);

        if (law.GetProperty("searchScope").GetString() != "official-law-content" ||
            title.GetProperty("searchScope").GetString() != "official-law-title" ||
            !repeat.GetProperty("cached").GetBoolean() ||
            regulation.GetProperty("sources")[0].GetProperty("legislationType").GetString() != "universite-yonetmeligi" ||
            regulation.GetProperty("sources")[0].GetProperty("id").GetString() != "mevzuat:8:5:200712937" ||
            !seen.SequenceEqual(new[] { ("Kanun", "OsmanliKanunu", "3"), ("TumYonetmelik", "8", "3"), ("Kanun", "OsmanliKanunu", "2") }))
        {
            throw new Exception("Content, type or cache routing failed.");
        }

        clock.Now += RequestBudget.MinimumInterval;
        try
        {
            await Capture(wrongCategory);
            throw new Exception("Unexpected upstream type was accepted.");
        }
        catch (ResearchFailure error) when (error.Code == "source-changed") { }

        Console.WriteLine("Legislation OK · official field and type · cache isolation · wrong-type response rejected");

        async Task<JsonElement> Capture(SearchRequest request) =>
            JsonSerializer.SerializeToElement(await search.Run(request, CancellationToken.None),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
}
