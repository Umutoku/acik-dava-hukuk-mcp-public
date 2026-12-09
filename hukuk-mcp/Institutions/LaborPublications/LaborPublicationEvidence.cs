using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed partial record LaborPublicationEvidence(string Sha256, bool Verified, string? Number = null,
    DateOnly? DocumentDate = null, DateOnly? VersionAsOf = null, string? ApprovalNumber = null,
    DateOnly? GazettePublishedOn = null, string? GazetteIssue = null, DateOnly? AmendmentApplicablePeriodFrom = null,
    string? AmendmentDecisionNumber = null, DateOnly? AmendmentDecisionDate = null, int? PageCount = null,
    string? AttachmentVerification = null)
{
    internal const string NoHeaderText = "no-header-text";
    internal const string HeaderIdentityIncomplete = "header-identity-incomplete";
    private static readonly string[] TurkishFoldedMonths =
        ["ocak", "subat", "mart", "nisan", "mayis", "haziran", "temmuz", "agustos", "eylul", "ekim", "kasim", "aralik"];
    internal static LaborPublicationEvidence Verify(string source, LaborPublication row, byte[] bytes, CancellationToken cancellation,
        string? documentMedia = null)
    {
        cancellation.ThrowIfCancellationRequested();
        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        string header;
        string additional = "";
        int? pageCount = null;
        try
        {
            switch (documentMedia ?? row.Media)
            {
                case LaborPublication.Word when bytes.AsSpan().StartsWith("PK\x03\x04"u8):
                    header = Normalize(LocalDocumentText.Read("official.docx", bytes, cancellation).Text, 5000);
                    break;
                case LaborPublication.Pdf when bytes.AsSpan().StartsWith("%PDF-"u8):
                    using (var pdf = PdfDocument.Open(bytes))
                    {
                        pageCount = pdf.NumberOfPages;
                        header = ReadPage(pdf, 1, 5000);
                        cancellation.ThrowIfCancellationRequested();
                        if (row.Kind == LaborPublication.Standard && pdf.NumberOfPages >= 3)
                            additional = ReadPage(pdf, 3, 11000);
                    }
                    break;
                default:
                    throw LaborStandardsSearchClient.Unverified();
            }
        }
        catch (Exception error) when (error is not (OutOfMemoryException or OperationCanceledException or ResearchFailure))
        {
            throw LaborStandardsSearchClient.Unverified();
        }
        cancellation.ThrowIfCancellationRequested();
        return VerifyHeader(source, row, sha, header, additional) with { PageCount = pageCount };
    }

    internal static LaborPublicationEvidence VerifyHeader(string source, LaborPublication row, string sha,
        string header, string additional = "")
    {
        if (header.Length == 0)
            return new(sha, false, AttachmentVerification: NoHeaderText);
        return source switch
        {
            LaborStandardsSearchClient.Sgk when row.Kind == LaborPublication.Circular => VerifySgk(row, sha, header),
            LaborStandardsSearchClient.Sgk => VerifySgkRegulation(row, sha, header),
            LaborStandardsSearchClient.Iskur => VerifyIskur(row, sha, header),
            LaborStandardsSearchClient.Kgk => VerifyKgk(row, sha, header, additional),
            _ => throw LaborStandardsSearchClient.Unverified()
        };
    }

    private static LaborPublicationEvidence VerifySgk(LaborPublication row, string sha, string header)
    {
        var body = header[..Math.Min(header.Length, 900)];
        var number = SgkCircularNumber().Match(body);
        var date = SgkCircularDate().Match(body);
        if (!body.Contains("sosyal guvenlik kurumu baskanligi", StringComparison.Ordinal) ||
            !number.Success || !TryDay(date.Groups["date"].Value, out var signed))
            return new(sha, false, AttachmentVerification: HeaderIdentityIncomplete);
        if (number.Groups["number"].Value != row.Number || signed != row.DocumentDate)
            throw LaborStandardsSearchClient.Unverified();
        return new(sha, true, row.Number, DocumentDate: signed);
    }

    private static LaborPublicationEvidence VerifySgkRegulation(LaborPublication row, string sha, string header)
    {
        var match = GazetteHeading().Match(header);
        if (!header.Contains(Normalize(row.Title, 500), StringComparison.Ordinal) || !match.Success ||
            !TryDay(match.Groups["date"].Value, out var published) || published != row.GazettePublishedOn ||
            match.Groups["issue"].Value != row.GazetteIssue || !SgkAmendmentExcerpt().IsMatch(header))
            throw LaborStandardsSearchClient.Unverified();
        return new(sha, true, GazettePublishedOn: published, GazetteIssue: match.Groups["issue"].Value);
    }

    private static LaborPublicationEvidence VerifyIskur(LaborPublication row, string sha, string header)
    {
        var body = header[..Math.Min(header.Length, 1000)];
        if (!body.Contains(Normalize(row.Title, 500), StringComparison.Ordinal))
            throw LaborStandardsSearchClient.Unverified();
        if (row.Kind == LaborPublication.Regulation)
            return new(sha, true);
        var circular = IskurCircularNumber().Match(body).WithoutAbsent("number");
        if (row.Number.Length > 0 && circular != row.Number)
            throw LaborStandardsSearchClient.Unverified();
        var approval = IskurApproval().Match(body);
        var approved = TryDay(approval.Groups["date"].Value, out var date) ? date : (DateOnly?)null;
        var approvalNumber = approval.WithoutAbsent("approval");
        if (row.VersionAsOf is { } expected && (approved != expected ||
            approvalNumber != LaborPublicationAddresses.IskurArchiveApprovalNumber))
            throw LaborStandardsSearchClient.Unverified();
        return new(sha, true, circular, VersionAsOf: approved, ApprovalNumber: approvalNumber);
    }

    private static LaborPublicationEvidence VerifyKgk(LaborPublication row, string sha, string header, string additional)
    {
        var pieces = row.Number.Split(' ', 2);
        var number = pieces.Length == 2 ? pieces[1] : "";
        var code = SearchText.FoldTurkish(row.Number);
        var padded = " " + header + " ";
        var identifies = padded.Contains(" " + code + " ", StringComparison.Ordinal) ||
            padded.Contains(" standardi " + number + " ", StringComparison.Ordinal);
        if (!identifies || !header.Contains(Normalize(row.Title, 500), StringComparison.Ordinal))
            throw LaborStandardsSearchClient.Unverified();

        var amendment = KgkAmendment().Matches(additional).Cast<Match>().LastOrDefault();
        if (amendment is null)
            return new(sha, true, row.Number);
        DateOnly? EvidenceDate(string field) => TryDay(amendment.Groups[field].Value, out var day) ? day : null;
        return new(sha, true, row.Number,
            GazettePublishedOn: EvidenceDate("published"),
            GazetteIssue: amendment.WithoutAbsent("issue"),
            AmendmentApplicablePeriodFrom: EvidenceDate("applies"),
            AmendmentDecisionNumber: amendment.WithoutAbsent("decision"),
            AmendmentDecisionDate: EvidenceDate("decided"));
    }

    private static string ReadPage(PdfDocument pdf, int page, int limit) =>
        Normalize(ContentOrderTextExtractor.GetText(pdf.GetPage(page)), limit);

    internal static string Normalize(string value, int limit = int.MaxValue) => SearchText.FoldTurkish(
        RegulatorPublicationMarkup.Compact(value[..Math.Min(value.Length, limit)].Normalize(NormalizationForm.FormKC)));

    private static bool TryDay(string value, out DateOnly date)
    {
        if (RegulatorPublicationMarkup.TryDay(value, out date))
            return true;
        var pieces = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (pieces.Length != 3)
            return false;
        var month = Array.IndexOf(TurkishFoldedMonths, pieces[1]) + 1;
        return month > 0 && RegulatorPublicationMarkup.TryDay($"{pieces[0]}.{month}.{pieces[2]}", out date);
    }

    [GeneratedRegex(@"\bgenelge\s*(?<number>[12][0-9]{3}/[1-9][0-9]{0,5})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SgkCircularNumber();

    [GeneratedRegex(@"(?:(?:\btarih\s*:\s*)(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b|(?<date>[0-9]{1,2} [a-z]+ [12][0-9]{3})\s+genelge)",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SgkCircularDate();

    [GeneratedRegex(@"(?<date>[0-9]{1,2} [a-z]+ [12][0-9]{3})[^0-9]{4,90}resmi gazete\s*sayi\s*:\s*(?<issue>[1-9][0-9]{3,5})",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex GazetteHeading();

    [GeneratedRegex(@"\bmadde 28\s*[–—-]", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SgkAmendmentExcerpt();

    [GeneratedRegex(@"\bgenelge\s*\((?<number>[12][0-9]{3}/[1-9][0-9]{0,5})\)",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IskurCircularNumber();

    [GeneratedRegex(@"makaminin (?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4}) tarih ve (?<approval>[1-9][0-9]{4,11}) sayili olurlari",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IskurApproval();

    [GeneratedRegex(@"(?<decided>[0-9]{1,2}/[0-9]{1,2}/[0-9]{4})\s+tarih ve\s+(?<decision>[1-9][0-9]{2,7})\s+sayili kurul karariyla\s+(?<applies>[0-9]{1,2}/[0-9]{1,2}/[0-9]{4})\s+tarihinde ve sonrasinda baslayacak hesap donemlerinin denetiminde uygulanmak uzere\s+(?<published>[0-9]{1,2}/[0-9]{1,2}/[0-9]{4})\s+tarihli ve\s+(?<issue>[1-9][0-9]{3,5})\s+sayili resmi gazete",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex KgkAmendment();
}

internal static class LaborPublicationMatch
{
    internal static string? WithoutAbsent(this Match match, string field) =>
        match.Groups[field] is { Success: true } group ? group.Value : null;
}
