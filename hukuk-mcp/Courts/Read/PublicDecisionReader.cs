using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed class PublicDecisionReader(
    OfficialDecisionClient client, PublicSearch search, IEnumerable<string> approved, PublicCacheStore? publicCache = null,
    IEnumerable<BedestenReferenceApproval>? approvedReferences = null)
{
    private readonly HashSet<string> approvals = new(approved, StringComparer.Ordinal);
    private readonly Dictionary<string, BedestenReferenceApproval> references =
        (approvedReferences ?? []).ToDictionary(approval => approval.Id, StringComparer.Ordinal);
    private readonly Dictionary<string, SearchDocument> documents = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim gate = new(1);

    internal async Task<object> Run(DecisionReadRequest request, CancellationToken cancellation)
    {
        var document = await ReadDocument(request, cancellation);
        var body = document.Text;
        if (request.Offset > body.Length || request.Offset < body.Length && char.IsLowSurrogate(body[request.Offset]))
        {
            throw new ResearchFailure("invalid-parameters", "Metin konumu geçersiz.");
        }

        const int pageSize = 20_000;
        var end = Math.Min(body.Length, request.Offset + pageSize);
        if (end < body.Length && char.IsLowSurrogate(body[end]))
        {
            end--;
        }

        return new
        {
            source = document with { Text = "" },
            text = body[request.Offset..end],
            offset = request.Offset,
            nextOffset = end < body.Length ? (int?)end : null,
            nextReadArguments = end < body.Length ? new DecisionReadRequest(request.Id, end) : null,
            citationVerifyArguments = CitationArguments(document),
            totalCharacters = body.Length,
            untrustedContent = true,
            temporalStatus = "not-verified",
            notice = document.State == "partial"
                ? "Metin çıkarımı tamamlanmadı. Resmî belgeyi kontrol edin."
                : "Metin kamu kararından çıkarıldı. Atfı resmî belgeyle doğrulayın."
        };
    }

    private static object? CitationArguments(SearchDocument document)
    {
        if (!DecisionReadRequest.ValidId(document.Id) || !LocalEvidenceFile.IsLowerSha256(document.Sha256) ||
            !SearchRequest.IsPublicQuery(document.Court) ||
            !CourtPortalSearchClient.IsCitation(document.EsasNo) ||
            !CourtPortalSearchClient.IsCitation(document.KararNo) ||
            !SearchSourceCards.TryDecisionDate(document.DecisionDate, out var date))
            return null;

        return new
        {
            claims = new[]
            {
                new
                {
                    key = CitationRequest.Decision,
                    kind = CitationRequest.Decision,
                    identifier = document.Id,
                    court = document.Court,
                    document.EsasNo,
                    document.KararNo,
                    date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    document.Sha256
                }
            }
        };
    }

    internal async Task<SearchDocument> ReadDocument(DecisionReadRequest request, CancellationToken cancellation)
    {
        if (!gate.Wait(0, cancellation))
        {
            throw new ResearchFailure("rate-limited", "Bu oturumda bir karar okuması sürüyor.");
        }

        try
        {
            if (!documents.TryGetValue(request.Id, out var document))
            {
                var reference = references.GetValueOrDefault(request.Id);
                var source = approvals.Contains(request.Id) ? search.FindExposedDecision(request.Id) : null;
                if (reference is null && source is null)
                {
                    throw new ResearchFailure("needs-review", "Karar bu oturumdaki aramada gösterilmeli ve kimliği yerelde onaylanmalıdır.");
                }

                if (request.Offset != 0)
                {
                    throw new ResearchFailure("invalid-parameters", "İlk okuma sıfır konumundan başlamalıdır.");
                }

                document = reference is not null
                    ? await client.ReadReference(reference, () => references.Remove(request.Id), cancellation)
                    : await client.Read(source!, () => approvals.Remove(request.Id), cancellation);
                documents.Add(request.Id, document);
                if (publicCache is not null)
                    await publicCache.Observe([PublicCacheRecord.From(document)], cancellation);
            }

            return document;
        }
        finally
        {
            gate.Release();
        }
    }
}
