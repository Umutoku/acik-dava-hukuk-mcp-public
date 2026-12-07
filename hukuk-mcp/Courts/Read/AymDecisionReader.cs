using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class AymDecisionReader(OfficialTransport transport, TimeProvider clock)
{
    private const int MaxJsonBytes = 5 * 1024 * 1024;
    private const string PortalPath = "/kbb/pages/search/";

    internal static string Link(string kind, Guid id)
    {
        var key = Convert.ToBase64String(Encoding.UTF8.GetBytes($"kbb:{id:D}")).TrimEnd('=')
            .Replace('+', '-').Replace('/', '_');
        return $"{CourtPortalSearchClient.AymOrigin}{PortalPath}{kind}?id={key}&type={kind}";
    }

    internal async Task<SearchDocument> Read(SearchDocument source, Action authorize, CancellationToken token)
    {
        var norm = source.Source == CourtDecisionSources.AymNorm;
        var kind = norm ? CourtDecisionSources.NormKind : CourtDecisionSources.IndividualKind;
        var id = Guid.ParseExact(source.Id[(source.Id.IndexOf(':') + 1)..], "D");
        using var message = new HttpRequestMessage(HttpMethod.Post, CourtPortalSearchClient.AymEndpoint)
        {
            Content = JsonContent.Create(new { id, kararTipi = kind, size = 1 })
        };
        var bytes = await transport.Fetch(message, MaxJsonBytes, "application/json", token, authorize);
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var rows = json.RootElement.GetProperty("data");
            if (rows.GetArrayLength() != 1)
                throw CourtDecisionEvidence.Mismatch();

            var row = rows[0];
            Verify(row, source, id, kind, norm);
            var document = row.GetProperty("icerik").GetString();
            if (string.IsNullOrWhiteSpace(document))
                throw CourtDecisionEvidence.Changed();
            return CourtDecisionEvidence.Build(source, Encoding.UTF8.GetBytes(document), "text/html", clock, token);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw CourtDecisionEvidence.Changed();
        }
    }

    private static void Verify(JsonElement row, SearchDocument source, Guid id, string kind, bool norm)
    {
        if (row.GetProperty("id").GetGuid() != id || row.GetProperty("kararTipi").GetString() != kind ||
            !CourtDecisionEvidence.SameDate(row.GetProperty("kararTarihi").GetString(), source.DecisionDate))
            throw CourtDecisionEvidence.Mismatch();

        if (!CourtPortalSearchClient.IsPublicAymRow(row, norm))
            throw new ResearchFailure("blocked", ResearchMessages.Get(ResearchMessages.CourtDecisionPrivacy));
        if (norm)
        {
            if (row.GetProperty("esasNo").GetString() != source.EsasNo ||
                row.GetProperty("kararNo").GetString() != source.KararNo ||
                source.Court != CourtDecisionSources.ConstitutionalCourt)
                throw CourtDecisionEvidence.Mismatch();
            return;
        }

        if (row.GetProperty("basvuruNo").GetString() != source.KararNo ||
            !CourtDecisionEvidence.SameCourt(row.GetProperty("kararVerenBirimLabel").GetString(), source.Court))
            throw CourtDecisionEvidence.Mismatch();
    }
}
