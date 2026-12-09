using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class ProcurementHandoffs
{
    private const string DecisionCopyPrefix = ProcurementSources.DecisionCopy + ":";
    private const string BulletinLabel = "Kamu İhale Bülteni ";
    private const string ApprovedBulletinSearch = "approved-local-bulletin-search";
    private const string MatchingBulletinPdf = "matching-bulletin-pdf";
    private const string TenderIdentity = "official-tender-identity";
    private const string DecisionPreview = "official-decision-preview";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static string? DecisionCopyIdentifier(string query)
    {
        var identifier = query.StartsWith(ProcurementSources.DecisionCopyUrl, StringComparison.Ordinal)
            ? query[ProcurementSources.DecisionCopyUrl.Length..].ToLowerInvariant()
            : query.StartsWith(DecisionCopyPrefix, StringComparison.OrdinalIgnoreCase)
                ? query[DecisionCopyPrefix.Length..].Trim().ToLowerInvariant()
                : null;
        return LocalEvidenceFile.IsLowerSha256(identifier) ? identifier : null;
    }

    internal static ResearchToolHandoff? DecisionCopy(string identifier) =>
        ResearchToolHandoff.ForOfficial(InstitutionRequest.PreviewTool, ProcurementSources.DecisionCopy, identifier, DecisionPreview);

    internal static ResearchToolHandoff? Tender(string registration) =>
        ProcurementSearchClient.RegistrationNumber().IsMatch(registration)
            ? ResearchToolHandoff.ForSearch(
                new(ProcurementSources.Tenders, ProcurementSources.EGovernmentQueryPrefix + " " + registration, 1, new()),
                TenderIdentity)
            : null;

    internal static ResearchToolHandoff? Bulletin(string registration, string publicationDate) =>
        ProcurementSearchClient.RegistrationNumber().IsMatch(registration) && SearchRequest.TryDate(publicationDate, out _)
            ? new(LocalSearchRequest.Tool,
                JsonSerializer.SerializeToElement(new { query = registration, mode = LocalSearchRequest.Exact,
                    sourceLabel = BulletinLabel + publicationDate }, Json),
                ApprovedBulletinSearch, LocalSearchRequest.PublicManifestFlag, null)
            : null;

    internal static ResearchToolHandoff? BulletinPdf(string registration, string digest, int page) =>
        ProcurementSearchClient.RegistrationNumber().IsMatch(registration) && LocalEvidenceFile.IsLowerSha256(digest) &&
        page is >= 1 and <= LocalSearchRequest.MaximumPage
            ? new(LocalSearchRequest.Tool,
                JsonSerializer.SerializeToElement(new { query = registration, mode = LocalSearchRequest.Exact, sha256 = digest, page }, Json),
                MatchingBulletinPdf, LocalSearchRequest.PublicManifestFlag, null)
            : null;

    internal static ResearchToolHandoff? BulletinRange(string query, string? from, string? to)
    {
        var range = new LocalBulletinRange(from, to);
        var mode = ProcurementSearchClient.RegistrationNumber().IsMatch(query) ? LocalSearchRequest.Exact : LocalSearchRequest.Lexical;
        if (!range.IsValidFor(new LocalSearchRequest(query, mode)))
            return null;
        var arguments = JsonSerializer.SerializeToElement(new { query, mode, bulletin = range }, Json);
        return new(LocalSearchRequest.Tool, arguments, ApprovedBulletinSearch, LocalSearchRequest.PublicManifestFlag);
    }
}
