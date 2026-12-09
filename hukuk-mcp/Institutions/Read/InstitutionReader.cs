using System.Security.Cryptography;
using System.Text;

namespace AcikDava.HukukMcp;

internal sealed class InstitutionReader(OfficialTransport transport, TimeProvider clock, IEnumerable<InstitutionRequest> approved,
    PublicCacheStore? publicCache = null)
{
    private readonly HashSet<InstitutionRequest> approvals = [.. approved];
    private readonly Dictionary<InstitutionRequest, OfficialPublicReadResult> cache = [];
    private readonly SemaphoreSlim gate = new(1);

    internal async Task<OfficialPublicReadResult> Run(InstitutionRequest input, CancellationToken token)
    {
        if (!gate.Wait(0, token))
        {
            throw new ResearchFailure("rate-limited", "Bu oturumda bir resmî belge sorgusu devam ediyor.");
        }

        try
        {
            if (cache.TryGetValue(input, out var cached))
            {
                return cached with { NetworkUsed = false };
            }
            if (!approvals.Contains(input))
            {
                throw new ResearchFailure("needs-review", "Kaynak ve belge kimliği için yerel onay gerekli.");
            }

            var address = OfficialInstitutionAddresses.OfficialPublicUrl(input.Source, input.Identifier);
            var uri = new Uri(address);
            if (!OfficialInstitutionAddresses.OfficialPublicRequest(uri))
            {
                throw new ResearchFailure("invalid-parameters", "Beklenen resmî istek adresi doğrulanamadı.");
            }

            var (media, maximum) = input.Source switch
            {
                "dergipark" => ("application/xml", 128 * 1024),
                "eurlex" or "infocuria" => ("application/sparql-results+json", 128 * 1024),
                "hudoc-metadata" => ("application/rss+xml", 128 * 1024),
                "kvkk" => ("text/html", 8 * 1024 * 1024),
                ProcurementSources.DecisionCopy => (ProcurementSources.Html, 2 * 1024 * 1024),
                "tbmm" => ("text/html", 512 * 1024),
                "tcmb-rates" => ("application/xml", 64 * 1024),
                _ => ("application/pdf", 8 * 1024 * 1024)
            };
            using var message = new HttpRequestMessage(HttpMethod.Get, uri);
            var bytes = await transport.Fetch(message, maximum, media, token, () => approvals.Remove(input));
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            var documents = InstitutionResearchHandoffs.Attach(input, Parse(input, address, bytes, token), hash);
            var result = new OfficialPublicReadResult(address, hash,
                clock.GetUtcNow().ToString("O"), documents[0], true, documents.Length > 1 ? documents[1..] : null);
            cache.Add(input, result);
            if (publicCache is not null)
                await publicCache.Observe(PublicCacheRecord.From(input, result), token);
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    private static OfficialPublicDocument[] Parse(InstitutionRequest input, string address, byte[] bytes, CancellationToken token)
    {
        try
        {
            return input.Source switch
            {
                "dergipark" => [DergiParkClient.Read(bytes, input.Identifier)],
                "eurlex" => [EurLexClient.Read(bytes, input.Identifier)],
                "hudoc-metadata" => HudocMetadataClient.Read(bytes, input.Identifier),
                "infocuria" => InfoCuriaClient.Read(bytes, input.Identifier),
                "kvkk" => [KvkkDecisionReader.Read(bytes, input.Identifier, html => DocumentText.Html(Encoding.UTF8.GetBytes(html), token))],
                ProcurementSources.DecisionCopy => [ProcurementDecisionCopyReader.Read(bytes, address, token)],
                "tbmm" => [PublicationRecords.ReadTbmm(bytes, address)],
                "tcmb-rates" => [PublicationRecords.ReadRate(bytes, input.Identifier, address)],
                _ => [OfficialDecisionPdfReader.Read(input.Source, DocumentText.Pdf(bytes, token, addPageMarkers: true).Text)]
            };
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw InstitutionDocumentParsing.Unrecognized();
        }
    }
}
