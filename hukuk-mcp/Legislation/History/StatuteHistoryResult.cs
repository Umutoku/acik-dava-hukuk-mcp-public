using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AcikDava.HukukMcp;

internal static class StatuteHistoryResult
{
    private const string EffectiveDate = "effectiveFrom";
    private const string PublicationDate = "publicationDate";
    private const string AcceptedDate = "acceptedOn";
    private const string GazetteIssue = "gazetteIssue";
    private const string TextUrl = "textEvidenceUrl";
    private const string OriginalTextUrl = "originalTextEvidenceUrl";
    private const string AmendmentTextUrl = "amendmentTextEvidenceUrl";
    private const string PassageHash = "passageSha256";
    private const string GazettePdfUrl = "gazettePdfEvidenceUrl";
    private const string VersionState = "historical-version";
    private const string ChainState = "change-evidence";
    private const string ReuseBasis = "FSEK 31";
    private const string ReuseBasisUrl = "https://www.mevzuat.gov.tr/MevzuatMetin/1.3.5846.pdf";

    internal static SearchPage Create(SearchRequest request, HistorySelection selection,
        (string Passage, string Hash) original, (string Change, string Reconstructed, string Hash) amendment,
        (string? Pdf, ResearchFailure? Failure) gazette, TimeProvider clock)
    {
        var change = selection.Provision.Amendment;
        var first = Record(request, selection, selection.Original, original.Hash, original.Passage,
            change.EffectiveFrom.AddDays(-1), gazette, clock);
        var changed = Record(request, selection, change, amendment.Hash,
            selection.Chain ? amendment.Change : amendment.Reconstructed, selection.ReviewedThrough, gazette, clock);
        return selection.Chain
            ? new SearchPage([first, changed], 2, 2, SearchScope: request.Source, IncompleteReason: gazette.Failure?.Message)
            : new SearchPage([selection.Date < change.EffectiveFrom ? first : changed], 1, 1, SearchScope: request.Source);
    }

    private static SearchDocument Record(SearchRequest request, HistorySelection selection, Enactment law, string hash,
        string passage, DateOnly through, (string? Pdf, ResearchFailure? Failure) gazette, TimeProvider clock)
    {
        var provision = selection.Provision;
        var (gazettePdf, gazetteFailure) = gazette;
        var details = new Dictionary<string, string>
        {
            [AcceptedDate] = Iso(law.AcceptedOn), [PublicationDate] = Iso(law.PublishedOn),
            [EffectiveDate] = Iso(law.EffectiveFrom), [GazetteIssue] = law.GazetteIssue,
            [TextUrl] = law.ChangeArticle is null ? selection.OriginalTextUrl : law.TextUrl,
            [OriginalTextUrl] = selection.OriginalTextUrl, [AmendmentTextUrl] = provision.Amendment.TextUrl,
            [PassageHash] = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(passage))),
            ["effectiveThrough"] = Iso(through), ["reviewedThrough"] = Iso(selection.ReviewedThrough),
            ["paragraph"] = provision.Paragraph, ["enactment"] = law.Law, ["effectiveArticle"] = law.EffectiveArticle
        };
        if (provision.EvidenceObservedOn is { } observed)
        {
            details["evidenceObservedOn"] = Iso(observed);
            details["coverageFrom"] = Iso(selection.Original.EffectiveFrom);
            details["reuseBasis"] = ReuseBasis;
            details["reuseBasisUrl"] = ReuseBasisUrl;
            details["textProvenance"] = law.ChangeArticle is null ? "official-original-extract" :
                selection.Chain ? "official-amendment-extract" : "locally-reconstructed-from-official-texts";
            details["sourceDocumentYears"] = law.ChangeArticle is not null && !selection.Chain
                ? $"{selection.Original.PublishedOn:yyyy},{law.PublishedOn:yyyy}"
                : law.PublishedOn.Year.ToString(CultureInfo.InvariantCulture);
        }
        if (law.ChangeArticle is not null)
        {
            details["changeArticle"] = law.ChangeArticle;
            if (gazettePdf is not null)
                details[GazettePdfUrl] = gazettePdf;
            if (gazetteFailure is not null)
            {
                details["gazetteVerificationError"] = gazetteFailure.Code;
                if (gazetteFailure.RetryAt is { } retryAt)
                    details["gazetteRetryAt"] = retryAt.ToString("O", CultureInfo.InvariantCulture);
            }
        }
        if (provision.Transition is not null)
            details["transition"] = provision.Transition;
        if (!selection.Chain)
            details["asOf"] = Iso(selection.Date);
        return new SearchDocument($"{request.Source}:{selection.Original.Law}:{provision.Article}:{law.Law}", request.Source,
            provision.Title, law.GazetteUrl, "", selection.Original.Law, "", Iso(law.PublishedOn), clock.GetUtcNow(), hash,
            passage, selection.Chain ? ChainState : VersionState) { Details = details };
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
