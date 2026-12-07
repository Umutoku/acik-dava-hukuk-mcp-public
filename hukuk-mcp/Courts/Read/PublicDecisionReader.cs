namespace AcikDava.HukukMcp;

internal sealed class PublicDecisionReader(
    OfficialDecisionClient client, PublicSearch search, IEnumerable<string> approved, PublicCacheStore? publicCache = null)
{
    private readonly HashSet<string> approvals = new(approved, StringComparer.Ordinal);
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
            totalCharacters = body.Length,
            untrustedContent = true,
            temporalStatus = "not-verified",
            notice = document.State == "partial"
                ? "Metin çıkarımı tamamlanmadı. Resmî belgeyi kontrol edin."
                : "Metin kamu kararından çıkarıldı. Atfı resmî belgeyle doğrulayın."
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
                if (!approvals.Contains(request.Id) || search.FindExposedDecision(request.Id) is not { } source)
                {
                    throw new ResearchFailure("needs-review", "Karar bu oturumdaki aramada gösterilmeli ve kimliği yerelde onaylanmalıdır.");
                }

                if (request.Offset != 0)
                {
                    throw new ResearchFailure("invalid-parameters", "İlk okuma sıfır konumundan başlamalıdır.");
                }

                document = await client.Read(source, () => approvals.Remove(request.Id), cancellation);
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
