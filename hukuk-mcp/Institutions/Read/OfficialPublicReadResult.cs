namespace AcikDava.HukukMcp;

internal sealed record OfficialPublicReadResult(
    string Url,
    string Sha256,
    string RetrievedAt,
    OfficialPublicDocument Document,
    bool NetworkUsed,
    OfficialPublicDocument[]? RelatedDocuments = null);
