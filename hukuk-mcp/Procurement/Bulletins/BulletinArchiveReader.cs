using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using UglyToad.PdfPig;

namespace AcikDava.HukukMcp;

internal sealed class BulletinArchiveReader(TimeProvider clock)
{
    internal const int ArchiveLimit = 32 * 1024 * 1024;
    internal const string PartialScope = "ekap-bulletin-partial";
    private const string PublicationSuffix = ".pdf";
    private const string OutcomeSuffix = "_SONUC.pdf";
    private const int MaxPagesForLookup = 450;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal SearchPage Read(byte[] bytes, SearchRequest request, DateOnly date, BulletinType type, CancellationToken token)
    {
        var prefix = FormattableString.Invariant($"BULTEN_{date:ddMMyyyy}_{type.FileTag}");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<SearchDocument>();
        var partial = false;
        if (!IsArchive(bytes))
            throw InvalidResponse();
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes, writable: false));
            if (zip.Entries.Count is < 1 or > 2)
                throw InvalidResponse();
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName;
                var outcome = name == prefix + OutcomeSuffix;
                if ((!outcome && name != prefix + PublicationSuffix) || !seen.Add(name) || entry.Length is <= 0 or > ArchiveLimit)
                    throw InvalidResponse();
                var section = outcome ? "sonuc" : "ilan";
                var ikn = request.Filters.Ikn;
                var (pdfBytes, pageCount, evidence) = ReadPdf(entry, ikn, outcome, token);
                if (evidence is not null)
                {
                    partial |= pageCount > MaxPagesForLookup;
                    if (evidence.Matches.Count == 0)
                        continue;
                }
                var title = string.Format(Turkish, ResearchMessages.Get(outcome ? ResearchMessages.OutcomeBulletin : ResearchMessages.NoticeBulletin), type.Label, request.Query);
                var hash = Convert.ToHexStringLower(SHA256.HashData(pdfBytes));
                var documentId = $"{request.Source}:{request.Query}:{type.Code}:{section}";
                if (evidence is null)
                {
                    results.Add(Document(documentId, Details()));
                    continue;
                }
                foreach (var (noticeType, page) in evidence.Matches)
                {
                    var details = Details();
                    var label = NoticeLabel(noticeType);
                    details["ikn"] = ikn!;
                    details["noticeType"] = noticeType;
                    details["noticeTypeLabel"] = label;
                    details["matchPage"] = page.ToString(CultureInfo.InvariantCulture);
                    if (evidence.ReferencePage is { } referencePage && referencePage < page)
                        details["referencePage"] = referencePage.ToString(CultureInfo.InvariantCulture);
                    results.Add(Document($"{documentId}:{ikn}:{noticeType}", details) with
                    {
                        Title = $"{label} · {title}",
                        NextAction = ProcurementHandoffs.BulletinPdf(ikn!, hash, page)
                    });
                }

                Dictionary<string, string> Details() => new()
                {
                    ["publicationDate"] = request.Query, ["procurementType"] = request.Filters.ProcurementType!,
                    ["bulletinSection"] = section, ["fileName"] = name, ["pdfPages"] = pageCount.ToString(CultureInfo.InvariantCulture)
                };
                SearchDocument Document(string id, Dictionary<string, string> details) =>
                    new(id, request.Source, title, ProcurementSources.BulletinForm, "", ikn ?? "", "", request.Query,
                        clock.GetUtcNow(), hash) { Details = details };
            }
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw InvalidResponse();
        }
        if (partial && results.Count == 0)
            throw new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.BulletinPageLimit));
        return new SearchPage(results, results.Count, Math.Max(2, results.Count),
            SearchScope: partial ? PartialScope : request.Source, TotalKnown: !partial, HasMore: false,
            IncompleteReason: partial ? ResearchMessages.Get(ResearchMessages.BulletinPartial) : null);
    }

    private static (byte[] Bytes, int PageCount, BulletinNoticeClassifier.Evidence? Evidence) ReadPdf(
        ZipArchiveEntry entry, string? ikn, bool outcome, CancellationToken token)
    {
        using var stream = entry.Open();
        var bytes = new byte[checked((int)entry.Length)];
        stream.ReadExactly(bytes);
        if (!bytes.AsSpan().StartsWith("%PDF-"u8) || stream.ReadByte() != -1)
            throw InvalidResponse();
        token.ThrowIfCancellationRequested();
        using var pdf = PdfDocument.Open(bytes);
        var evidence = ikn is null ? null : BulletinNoticeClassifier.Read(pdf, ikn, outcome, MaxPagesForLookup, token);
        return (bytes, pdf.NumberOfPages, evidence);
    }

    internal static bool IsArchive(byte[] bytes) => bytes.AsSpan().StartsWith("PK\u0003\u0004"u8);

    private static string NoticeLabel(string type) => ResearchMessages.Get(type switch
    {
        BulletinNoticeClassifier.Preliminary => ResearchMessages.BulletinPreliminaryLabel,
        BulletinNoticeClassifier.Initial => ResearchMessages.BulletinInitialLabel,
        BulletinNoticeClassifier.Correction => ResearchMessages.BulletinCorrectionLabel,
        BulletinNoticeClassifier.Cancellation => ResearchMessages.BulletinCancellationLabel,
        BulletinNoticeClassifier.Outcome => ResearchMessages.BulletinOutcomeLabel,
        _ => ResearchMessages.BulletinUnverifiedLabel
    });

    internal static ResearchFailure InvalidResponse() => new("source-changed", ResearchMessages.Get(ResearchMessages.BulletinResponse));
}
