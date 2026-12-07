using System.Security.Cryptography;

namespace AcikDava.HukukMcp;

internal static class CourtDecisionEvidence
{
    private const int MaxDocumentBytes = 3 * 1024 * 1024;

    internal static SearchDocument Build(SearchDocument source, byte[] bytes, string? mediaType, TimeProvider clock,
        CancellationToken token, int version = 0)
    {
        if (bytes.Length > MaxDocumentBytes)
            throw new ResearchFailure("too-large", ResearchMessages.Get(ResearchMessages.ResponseTooLarge));

        var (text, partial) = mediaType switch
        {
            "text/html" => (DocumentText.Html(bytes, token), false),
            "application/pdf" => DocumentText.Pdf(bytes, token, addPageMarkers: true),
            _ => throw new ResearchFailure("unsupported", ResearchMessages.Get(ResearchMessages.CourtDecisionMedia))
        };
        if (text.Count(char.IsLetter) < 20)
            throw DecisionReadRequest.IsBedestenId(source.Id)
                ? new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.CourtDecisionUnreadable))
                : Changed();
        var capped = text.Length > DocumentText.MaximumLength;
        var end = Math.Min(text.Length, DocumentText.MaximumLength);
        if (end < text.Length && char.IsLowSurrogate(text[end]))
            end--;

        return source with
        {
            Text = text[..end],
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            State = partial || capped ? "partial" : "text",
            Version = version,
            RetrievedAt = clock.GetUtcNow()
        };
    }

    internal static bool SameDate(string? observed, string expected) => observed is not null &&
        SearchSourceCards.TryDecisionDate(observed, out var date) &&
        SearchSourceCards.TryDecisionDate(expected, out var expectedDate) && date == expectedDate;

    internal static bool SameCourt(string? observed, string expected) =>
        !string.IsNullOrWhiteSpace(observed) && !string.IsNullOrWhiteSpace(expected) &&
        string.Equals(SearchText.FoldTurkish(observed.Trim()), SearchText.FoldTurkish(expected.Trim()), StringComparison.Ordinal);

    internal static ResearchFailure Mismatch() =>
        new("identity-unverified", ResearchMessages.Get(ResearchMessages.CourtDecisionIdentity));

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.CourtDecisionResponse));
}
