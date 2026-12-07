using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using static AcikDava.HukukMcp.CivicPublicationRecords;

namespace AcikDava.HukukMcp;

internal sealed class CivicPoliticalDecisions(OfficialTransport transport, TimeProvider clock)
{
    private const string PoliticalKind = "SiyasiParti";
    private const int PageSize = 5;
    private const int JsonLimit = 3 * 1024 * 1024;

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var criteria = new Dictionary<string, object>
        {
            ["kararTipi"] = PoliticalKind, ["page"] = 0, ["size"] = PageSize,
            ["kararNo"] = request.Query
        };
        if (request.Filters.EsasNo is { } docket)
            criteria["esasNo"] = docket;
        using var lookup = new HttpRequestMessage(HttpMethod.Post, AymEndpoint) { Content = JsonContent.Create(criteria) };
        var response = await transport.Fetch(lookup, JsonLimit, "application/json", cancellation, authorize);
        return Read(response, request.Query, request.Filters.EsasNo, clock.GetUtcNow());
    }

    internal static SearchPage Read(byte[] bytes, string decision, string? docket, DateTimeOffset now)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            var rows = root.GetProperty("data");
            var total = root.GetProperty("total").GetInt32();
            if (rows.GetArrayLength() > PageSize || total < rows.GetArrayLength())
                throw CivicPublicationSearchClient.Changed();

            var records = new List<SearchDocument>();
            foreach (var row in rows.EnumerateArray())
            {
                if (Field(row, "kararTipi") != PoliticalKind || !Guid.TryParseExact(Field(row, "id"), "D", out var id))
                    throw CivicPublicationSearchClient.Changed();
                if (!CourtPortalSearchClient.IsPublicAymRow(row, true))
                    continue;

                var resolvedDocket = Field(row, "esasNo");
                var resolvedDecision = Field(row, "kararNo");
                if (!CourtPortalSearchClient.IsCitation(resolvedDocket) || resolvedDecision != decision ||
                    docket is not null && docket != resolvedDocket || !TryDate(Field(row, "kararTarihi"), out var decided))
                    throw CivicPublicationSearchClient.Unverified();
                var details = new Dictionary<string, string> { ["documentKind"] = PoliticalDecision,
                    ["indexUrl"] = AymIndex, ["proof"] = "official-index-metadata" };
                CopyField(details, "caseType", Field(row, "kararTuruLabel"));
                CopyField(details, "caseOutcome", Field(row, "kararSonucuDosyaSonucuLabel"));
                CopyField(details, "gazetteIssue", Field(row, "resmiGazeteSayisi"));
                if (TryDate(Field(row, "resmiGazeteTarihi"), out var published))
                    details["gazettePublishedOn"] = Iso(published);
                var link = (new Uri(AymDecisionReader.Link(PoliticalKind, id))).PathAndQuery;
                records.Add(new SearchDocument($"{CivicPublicationSearchClient.Aym}:{id:D}", CivicPublicationSearchClient.Aym,
                    $"AYM Siyasi Parti · E. {resolvedDocket} / K. {resolvedDecision}", AymPortal + link,
                    AymPublisher, resolvedDocket, resolvedDecision, Iso(decided), now) { Details = details });
            }
            return new(records, records.Count, PageSize, SearchScope: PoliticalDecision,
                TotalKnown: total == records.Count, HasMore: false);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw CivicPublicationSearchClient.Changed();
        }
    }

    private static string Field(JsonElement row, string field) => CourtPortalSearchClient.Field(row, field);

    private static bool TryDate(string text, out DateOnly result) =>
        DateOnly.TryParseExact(text, ["yyyy-MM-dd", "d/M/yyyy", "d.M.yyyy"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out result);

    private static void CopyField(Dictionary<string, string> target, string name, string value)
    {
        if (value.Length > 0 && !value.Contains('<') && !value.Contains('>'))
            target[name] = value;
    }
}
