using System.Globalization;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed record LocalBulletinRange(string? From, string? To,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ProcurementType = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BulletinSection = null)
{
    private const int MaximumDays = 31;

    internal bool IsValidFor(LocalSearchRequest request) =>
        SearchRequest.TryDate(From, out var from) && SearchRequest.TryDate(To, out var to) &&
        to >= from && to.DayNumber - from.DayNumber < MaximumDays && request.Page is null &&
        ProcurementType is (null or "mal" or "yapim" or "hizmet" or "danismanlik") &&
        BulletinSection is (null or "ilan" or "sonuc") &&
        SearchRequest.IsPublicQuery(request.Query) && (request.Mode switch
        {
            LocalSearchRequest.Exact => ProcurementSearchClient.RegistrationNumber().IsMatch(request.Query),
            LocalSearchRequest.Lexical => LocalSearchRequest.Terms(request.Query) is { Length: <= 12 } terms &&
                terms.Any(term => term.Length >= 3),
            _ => false
        });

    internal bool Includes(LocalBulletinEdition edition) =>
        (ProcurementType is null || edition.Category == ProcurementType) &&
        (BulletinSection is null || edition.IsOutcome == (BulletinSection == "sonuc"));
}

internal static class LocalBulletinSearch
{
    private const int RequestPageLimit = 1200;

    internal static LocalBulletinResult Read(string manifest, LocalSearchRequest request,
        LocalBulletinRange range, CancellationToken token)
    {
        var (grants, manifestHash) = LocalIndexManifest.Open(manifest, LocalCorpus.Public, token);
        var directory = Path.GetDirectoryName(manifest)!;
        SearchRequest.TryDate(range.From, out var from);
        SearchRequest.TryDate(range.To, out var to);
        var selected = grants.Select(LocalBulletinEdition.FromGrant).OfType<LocalBulletinEdition>()
            .Where(edition => edition.Date >= from && edition.Date <= to && range.Includes(edition) &&
                MatchesSelection(edition.Grant, request))
            .OrderBy(edition => edition.Date).ThenBy(edition => edition.Grant.Id, StringComparer.Ordinal)
            .ToArray();

        var hits = new List<LocalBulletinHit>();
        var scanned = new List<LocalBulletinCoverage>();
        var completedEditions = new HashSet<(DateOnly Date, string Sha256)>();
        var remainingPages = RequestPageLimit;
        var totalMatches = 0;
        foreach (var edition in selected)
        {
            token.ThrowIfCancellationRequested();
            var key = (edition.Date, edition.Grant.Sha256.ToLowerInvariant());
            if (completedEditions.Contains(key))
                continue;
            var scan = edition.Scan(directory, request, remainingPages, token);
            if (scan.Coverage.PagesScanned > 0)
                completedEditions.Add(key);
            scanned.Add(scan.Coverage);
            hits.AddRange(scan.Hits);
            remainingPages -= scan.Coverage.PagesScanned;
            totalMatches += scan.TotalMatches;
        }

        if (LocalIndexManifest.Open(manifest, LocalCorpus.Public, token).Hash != manifestHash)
            throw LocalEvidenceFile.Unavailable();

        var coveredDays = scanned.Where(edition => edition.PagesScanned > 0)
            .Select(edition => edition.PublicationDate).ToHashSet(StringComparer.Ordinal);
        var uncoveredDates = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(offset => Date(from.AddDays(offset)))
            .Where(day => !coveredDays.Contains(day)).ToArray();
        var partialDates = scanned.Where(edition => edition.Status != "scanned" &&
                coveredDays.Contains(edition.PublicationDate))
            .Select(edition => edition.PublicationDate).Distinct(StringComparer.Ordinal).ToArray();
        return new("approved-local-ekap-bulletins", request.Mode, Date(from), Date(to), false,
            uncoveredDates, partialDates, scanned, totalMatches, totalMatches > request.Limit,
            hits.Take(request.Limit).ToArray(), true);
    }

    internal static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static bool MatchesSelection(LocalIndexGrant grant, LocalSearchRequest request) =>
        (request.SourceLabel is null || request.SourceLabel.Equals(grant.SourceLabel, StringComparison.OrdinalIgnoreCase)) &&
        (request.Sha256 is null || request.Sha256.Equals(grant.Sha256, StringComparison.OrdinalIgnoreCase));
}

internal sealed record LocalBulletinResult(string Scope, string Mode, string From, string To, bool NetworkRequested,
    string[] UncoveredDates, string[] PartialDates, IReadOnlyList<LocalBulletinCoverage> Editions, int TotalMatches, bool Truncated,
    IReadOnlyList<LocalBulletinHit> Hits, bool UntrustedContent);

internal sealed record LocalBulletinCoverage(string Id, string PublicationDate, string ProcurementType,
    string BulletinSection, string SourceUrl, string Sha256, string Status, int PagesScanned, int? TotalPages);

internal sealed record LocalBulletinHit(string Id, string Ikn, string PublicationDate, string ProcurementType,
    string BulletinSection, string NoticeType, int NoticeStartPage, int PhysicalPage, string SourceUrl,
    string Sha256, string Passage);
