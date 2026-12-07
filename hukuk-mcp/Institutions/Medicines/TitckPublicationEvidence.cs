using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed partial record TitckPublicationEvidence(string Sha256, int? Revision = null, int? CoverRevision = null)
{
    private const string CosmeticListing = "#main_contents .tab-pane.active";
    private const string NoticeCard = "#v2DetailCard";
    private const string NoticeBody = ".v2-detail-body";
    private const string NoticeDate = ".detail-meta .meta-pill";
    private const string DocumentAnchors = "#main_contents .v2-doc-table-desktop a.doc-action-btn-download";
    private const string DateFormat = "dd.MM.yyyy";
    private const string TurkishLocale = "tr-TR";
    private const string BareAgencyHost = "titck.gov.tr";
    private const string EffectivenessClause = "madde 39- (1) bu yonetmelik yayimi tarihinden alti ay sonra yururluge girer";
    private const int GazetteHeaderLength = 650;
    private const int PdfHeaderLength = 1800;

    internal bool RevisionConflict => Revision != CoverRevision;

    internal static void VerifyListing(TitckPublication row, byte[] bytes)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        if (row.Kind == TitckPublicationCatalog.Regulation)
        {
            var link = html.QuerySelectorAll(CosmeticListing + " a[href]").FirstOrDefault(anchor =>
                anchor.GetAttribute("href") == TitckPublicationCatalog.MbsRecord);
            var text = Fold(link?.TextContent ?? "");
            if (!text.Contains(Fold(row.Title), StringComparison.Ordinal) ||
                !text.Contains(row.GazetteIssue!, StringComparison.Ordinal) ||
                !text.Contains(row.PublishedOn!.Value.ToString(DateFormat, CultureInfo.InvariantCulture), StringComparison.Ordinal))
                throw TitckPublicationSearchClient.Changed();
            return;
        }

        var notice = html.QuerySelector(NoticeCard);
        var noticeDay = notice?.QuerySelector(NoticeDate)?.TextContent;
        var body = Fold(notice?.QuerySelector(NoticeBody)?.TextContent ?? "");
        var anchorFound = html.QuerySelectorAll(DocumentAnchors).Any(anchor => PublishedLinkMatches(row, anchor));
        if (!RegulatorPublicationMarkup.TryDay(noticeDay ?? "", out var day) || day != TitckPublicationCatalog.OctoberNoticeDate ||
            !body.Contains($"{row.EffectiveOn.ToString(DateFormat, CultureInfo.InvariantCulture)} tarihli ve {row.ApprovalNumber} sayili makam oluru", StringComparison.Ordinal) ||
            !anchorFound)
            throw TitckPublicationSearchClient.Changed();
    }

    private static bool PublishedLinkMatches(TitckPublication row, IElement element)
    {
        var href = element.GetAttribute("href");
        return Uri.TryCreate(row.Index, href, out var target) && target.Scheme == Uri.UriSchemeHttps && target.IsDefaultPort &&
            target.IdnHost is OfficialBudgetHosts.Titck or BareAgencyHost && target.UserInfo.Length == 0 &&
            target.Query.Length == 0 && target.Fragment.Length == 0 && target.AbsolutePath == row.Document.AbsolutePath &&
            Fold(element.GetAttribute("title") ?? "").Contains(TitleMarker(row), StringComparison.Ordinal);
    }

    internal static TitckPublicationEvidence ReadRegulation(TitckPublication row, byte[] bytes)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var text = Fold(html.Body?.TextContent ?? "");
        var header = text[..Math.Min(text.Length, GazetteHeaderLength)];
        var date = Fold(row.PublishedOn!.Value.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo(TurkishLocale)));
        if (!header.Contains(date, StringComparison.Ordinal) ||
            !header.Contains($"sayi : {row.GazetteIssue} (mukerrer)", StringComparison.Ordinal) ||
            !header.Contains("turkiye ilac ve tibbi cihaz kurumundan", StringComparison.Ordinal) ||
            !header.Contains(Fold(row.Title), StringComparison.Ordinal) ||
            !text.Replace("39 -", "39-", StringComparison.Ordinal).Contains(EffectivenessClause, StringComparison.Ordinal) ||
            row.PublishedOn.Value.AddMonths(6) != row.EffectiveOn)
            throw TitckPublicationSearchClient.Unverified();
        return new(Sha(bytes));
    }

    internal static TitckPublicationEvidence ReadGuidance(TitckPublication row, byte[] bytes, CancellationToken cancellation)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw TitckPublicationSearchClient.Unverified();
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            if (pdf.NumberOfPages < 2)
                throw TitckPublicationSearchClient.Unverified();
            var cover = ReadPage(pdf, 1);
            cancellation.ThrowIfCancellationRequested();
            var header = ReadPage(pdf, 2);
            cancellation.ThrowIfCancellationRequested();
            return VerifyGuidanceHeaders(row, Sha(bytes), cover, header);
        }
        catch (Exception error) when (error is not (OutOfMemoryException or OperationCanceledException or ResearchFailure))
        {
            throw TitckPublicationSearchClient.Unverified();
        }
    }

    internal static TitckPublicationEvidence VerifyGuidanceHeaders(TitckPublication row, string sha, string cover, string header)
    {
        var coverCode = CoverCode().Match(cover);
        var revisions = RevisionDate().Matches(cover).Cast<Match>().ToArray();
        var latest = revisions.LastOrDefault();
        var documentHeader = HeaderCode().Match(header[..Math.Min(header.Length, 490)]);
        if (!cover.Contains(TitleMarker(row), StringComparison.Ordinal) ||
            !coverCode.Success || !documentHeader.Success || !MatchesCode(row, coverCode) || !MatchesCode(row, documentHeader) ||
            latest is null || !RegulatorPublicationMarkup.TryDay(latest.Groups["date"].Value, out var effectiveDay) ||
            effectiveDay != row.EffectiveOn || !RegulatorPublicationMarkup.TryDay(documentHeader.Groups["date"].Value, out var documentDay) ||
            documentDay != effectiveDay || !TryRevision(latest, out var revision) ||
            !TryRevision(documentHeader, out var pageRevision) || pageRevision != revision ||
            !TryRevision(coverCode, out var coverRevision))
            throw TitckPublicationSearchClient.Unverified();
        return new(sha, revision, coverRevision);
    }

    private static bool MatchesCode(TitckPublication row, Match result) =>
        Fold(row.Code).EndsWith("-" + result.Groups["number"].Value, StringComparison.Ordinal);

    private static bool TryRevision(Match result, out int revision) =>
        int.TryParse(result.Groups["revision"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out revision);

    private static string ReadPage(PdfDocument document, int page)
    {
        var text = ContentOrderTextExtractor.GetText(document.GetPage(page));
        return Fold(text[..Math.Min(text.Length, PdfHeaderLength)]);
    }

    private static string TitleMarker(TitckPublication row) => row.Code == TitckPublicationCatalog.ClaimsGuideId
        ? "iddialarina iliskin kilavuz" : "sinir teskil eden urunlere";

    private static string Fold(string value) => SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(value));
    private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    [GeneratedRegex(@"kud\s*-\s*klvz\s*-?\s*(?<number>[0-9]{2})\s*-?\s*rev[.\s]*(?<revision>[0-9]{1,2})", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CoverCode();

    [GeneratedRegex(@"(?<revision>[0-9]{1,2})\.\s*revizyon yururluk tarihi\s*(?<date>[0-9.]{10})", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RevisionDate();

    [GeneratedRegex(@"kud\s*-\s*klvz\s*-\s*(?<number>[0-9]{2})\s+[0-9./]{10}\s+(?<date>[0-9.]{10})\s+(?<revision>[0-9]{1,2})\s+[0-9]{1,2}/[0-9]{1,2}", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex HeaderCode();
}
