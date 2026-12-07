using System.Text;
using System.Text.Json;
using System.Xml;

namespace AcikDava.HukukMcp;

internal sealed class OfficialSearchClient(OfficialTransport transport, TimeProvider clock, CompetitionOpenDataset? competition = null)
{
    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token, string? knownPdf = null)
    {
        var execute = SearchSources.Find(request.Source)?.Execute ??
            throw new ResearchFailure("unsupported-source", ResearchMessages.Get(ResearchMessages.OfficialSearchPayload));
        try
        {
            return await execute(new(transport, clock, competition, knownPdf), request, authorize, token);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or FormatException or XmlException or DecoderFallbackException)
        {
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.OfficialSearchPayload));
        }
    }
}
