using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class YargitayDecisionReader(OfficialTransport transport, TimeProvider clock)
{
    private const int MaxJsonBytes = 5 * 1024 * 1024;

    internal async Task<SearchDocument> Read(SearchDocument source, Action authorize, CancellationToken token)
    {
        var id = Guid.ParseExact(source.Id[(CourtDecisionSources.CourtOfCassation.Length + 1)..], "D");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{CourtDecisionSources.YargitayApi}/karar/{id:D}");
        var bytes = await transport.Fetch(request, MaxJsonBytes, "application/json", token, authorize);
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var item = json.RootElement;
            if (item.GetProperty("id").GetGuid() != id ||
                Number(item, "dosyaYil", "dosyaSira") != source.EsasNo ||
                Number(item, "kararYil", "kararSira") != source.KararNo ||
                !CourtDecisionEvidence.SameDate(item.GetProperty("kararTarihi").GetString(), source.DecisionDate) ||
                !CourtDecisionEvidence.SameCourt(item.GetProperty("daireAdi").GetString(), source.Court))
                throw CourtDecisionEvidence.Mismatch();

            var document = item.GetProperty("kvtcontent").GetString();
            if (string.IsNullOrWhiteSpace(document))
                throw CourtDecisionEvidence.Changed();
            return CourtDecisionEvidence.Build(source, Encoding.UTF8.GetBytes(document), "text/html", clock, token);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw CourtDecisionEvidence.Changed();
        }
    }

    private static string Number(JsonElement row, string year, string number) =>
        string.Create(CultureInfo.InvariantCulture, $"{row.GetProperty(year).GetInt32()}/{row.GetProperty(number).GetInt32()}");
}
