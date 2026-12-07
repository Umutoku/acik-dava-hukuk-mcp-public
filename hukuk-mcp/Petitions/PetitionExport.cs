using System.Globalization;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record PetitionExportRequest(string LeftId, string RightId, string Kind, string? PreviewSha256 = null,
    PetitionEvidenceRequest[]? PublicSources = null)
{
    internal const string Report = "report";
    internal const string Draft = "draft";
}

internal sealed record PetitionEvidenceRequest(string Id, string Passage);

internal sealed class PetitionExport(PetitionComparison comparison, string? publicManifest = null)
{
    private const int DraftExcerptLimit = 8;
    private const int DraftExcerptLength = 400;
    private const string PreviewVersion = "1";
    private const int MaximumPublicSources = 6;
    private readonly PetitionComparison? publicReader = publicManifest is null ? null : new(publicManifest);

    internal static string Destination(string path)
    {
        if (!LocalEvidenceFile.IsLocalPath(path) ||
            Path.GetExtension(path).ToLowerInvariant() is not (LocalDocumentText.PdfExtension or LocalDocumentText.WordExtension or PetitionUdf.Extension) ||
            Path.GetFileName(path) is not { Length: >= 5 and <= 120 } name ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "." or ".."))
            throw PetitionComparison.Error("invalid-target", ResearchMessages.PetitionTarget);
        try
        {
            var target = Path.GetFullPath(path);
            LocalEvidenceFile.RequireRegularDirectory(Path.GetDirectoryName(target)!);
            return target;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw PetitionComparison.Error("invalid-target", ResearchMessages.PetitionTarget);
        }
    }

    internal (PetitionPreview Preview, PetitionReview Review, LocalIndexGrant[] PublicGrants) Preview(PetitionExportRequest request, string target,
        CancellationToken cancellation)
    {
        if (request.Kind is not (PetitionExportRequest.Report or PetitionExportRequest.Draft))
            throw PetitionComparison.Error("invalid-parameters", ResearchMessages.PetitionInput);
        var format = Path.GetExtension(target)[1..].ToLowerInvariant();
        if (format == PetitionUdf.Format && request.Kind != PetitionExportRequest.Draft)
            throw PetitionComparison.Error("invalid-parameters", ResearchMessages.PetitionUdfDraftOnly);
        var review = comparison.Compare(new(request.LeftId, request.RightId), cancellation);
        var sections = request.Kind == PetitionExportRequest.Report ? Report(review.Comparison) : Draft(review);
        var evidence = ReadPublicEvidence(request.PublicSources ?? [], cancellation);
        var sources = new[] { review.Comparison.Left, review.Comparison.Right }.Concat(evidence.Select(item => item.Source)).ToArray();
        if (evidence.Length > 0)
        {
            sections.Add(new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionPublicSources)));
            for (var index = 0; index < evidence.Length; index++)
            {
                var line = evidence[index].Passage;
                sections.Add(new(PetitionParagraphRole.Body, Reference(index + 3, line.Number, line.Page, line.Text)));
            }
        }
        sections.Add(new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionSources)));
        for (var index = 0; index < sources.Length; index++)
        {
            var source = sources[index];
            sections.Add(new(PetitionParagraphRole.Body, $"[{index + 1}] {source.Name} · {source.SourceLabel}"));
            sections.Add(new(PetitionParagraphRole.Detail, Format(ResearchMessages.PetitionEvidence, source.Id, source.Revision)));
            if (source.SourceUrl is not null)
                sections.Add(new(PetitionParagraphRole.Detail, source.SourceUrl));
            if (source.Status == "partial")
                sections.Add(new(PetitionParagraphRole.Detail, Message(ResearchMessages.PetitionPartial)));
        }
        var body = sections.ToArray();
        var hash = PetitionComparison.Hash(JsonSerializer.SerializeToUtf8Bytes(
            new { version = PreviewVersion, target, format, request.Kind, sources, body }, LocalSearchRequest.Wire));
        return (new(request.Kind, format, target, hash, sources, body, true), review,
            evidence.Select(item => item.Grant).ToArray());
    }

    internal object Save(PetitionExportRequest request, string target, CancellationToken cancellation)
    {
        var (preview, review, publicGrants) = Preview(request, target, cancellation);
        if (request.PreviewSha256 != preview.PreviewSha256)
            throw PetitionComparison.Error("preview-mismatch", ResearchMessages.PetitionPreviewMismatch);

        if (File.Exists(target) || Directory.Exists(target))
            throw PetitionComparison.Error("target-exists", ResearchMessages.PetitionTargetExists);
        var directory = Path.GetDirectoryName(target)!;
        byte[] bytes;
        try
        {
            bytes = preview.Format switch
            {
                "docx" => PetitionWord.Write(preview.Paragraphs),
                PetitionUdf.Format => PetitionUdf.Write(preview.Paragraphs),
                _ => PetitionPdf.Write(preview.Paragraphs)
            };
        }
        catch (Exception failure) when (failure is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw PetitionComparison.Error("render-failed", ResearchMessages.PetitionRender);
        }

        var staged = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
        var ownsStage = false;
        try
        {
            LocalEvidenceFile.RequireRegularDirectory(directory);
            using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsStage = true;
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }
            comparison.Revalidate(review.Grants, LocalCorpus.Private, cancellation);
            if (publicGrants.Length > 0)
                publicReader!.Revalidate(publicGrants, LocalCorpus.Public, cancellation);
            LocalEvidenceFile.RequireRegularDirectory(directory);
            cancellation.ThrowIfCancellationRequested();
            File.Move(staged, target, overwrite: false);
            ownsStage = false;
        }
        catch (IOException) when (File.Exists(target) || Directory.Exists(target))
        {
            throw PetitionComparison.Error("target-exists", ResearchMessages.PetitionTargetExists);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            throw PetitionComparison.Error("save-failed", ResearchMessages.PetitionSave);
        }
        finally
        {
            if (ownsStage)
            {
                try { File.Delete(staged); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        return new { saved = true, preview.Format, preview.Target, preview.PreviewSha256, sha256 = PetitionComparison.Hash(bytes) };
    }

    private PublicEvidence[] ReadPublicEvidence(PetitionEvidenceRequest[] requests, CancellationToken cancellation)
    {
        if (requests.Length == 0)
            return [];
        if (publicReader is null || publicManifest is null || requests.Length > MaximumPublicSources ||
            requests.Any(item => item is null || !LocalSearchRequest.SafeText(item.Id, 64) ||
                !LocalSearchRequest.SafeText(item.Passage, 160) || item.Passage.Trim().Length < 8) ||
            requests.DistinctBy(item => item.Id).Count() != requests.Length)
            throw PetitionComparison.Error("invalid-public-source", ResearchMessages.PetitionPublicEvidence);

        var (grants, manifestHash) = LocalIndexManifest.Open(publicManifest, LocalCorpus.Public, cancellation);
        var results = new List<PublicEvidence>();
        foreach (var request in requests)
        {
            var grant = grants.SingleOrDefault(item => item.Id == request.Id && item.SourceUrl is not null)
                ?? throw PetitionComparison.Error("needs-review", ResearchMessages.PetitionPublicEvidence);
            var document = publicReader.Read(grant, cancellation);
            var line = document.Lines.FirstOrDefault(line => line.Text.Contains(request.Passage, StringComparison.Ordinal))
                ?? throw PetitionComparison.Error("passage-unverified", ResearchMessages.PetitionPublicEvidence);
            results.Add(new(grant, document.Source, line with { Text = request.Passage }));
        }
        if (LocalIndexManifest.Open(publicManifest, LocalCorpus.Public, cancellation).Hash != manifestHash)
            throw LocalEvidenceFile.Unavailable();
        return results.ToArray();
    }

    private sealed record PublicEvidence(LocalIndexGrant Grant, PetitionSource Source, PetitionLine Passage);

    private static List<PetitionParagraph> Report(PetitionComparisonResult comparison)
    {
        var summary = comparison.Summary;
        var sections = new List<PetitionParagraph>
        {
            new(PetitionParagraphRole.Title, Message(ResearchMessages.PetitionReportTitle)),
            new(PetitionParagraphRole.Body, comparison.Notice),
            new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionSummary)),
            new(PetitionParagraphRole.Body, Format(ResearchMessages.PetitionCounts,
                summary.Unchanged, summary.Added, summary.Removed, summary.Modified, summary.Moved)),
            new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionChanges))
        };
        if (comparison.Rows.Length == 0)
            sections.Add(new(PetitionParagraphRole.Body, Message(ResearchMessages.PetitionNoChanges)));
        foreach (var row in comparison.Rows)
        {
            if (row.LeftNumber is { } left)
                sections.Add(new(PetitionParagraphRole.Body, Reference(1, left, row.LeftPage, row.Left)));
            if (row.RightNumber is { } right)
                sections.Add(new(PetitionParagraphRole.Body, Reference(2, right, row.RightPage, row.Right)));
        }
        if (comparison.Fields.Length > 0)
            sections.Add(new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionFields)));
        foreach (var field in comparison.Fields)
        {
            sections.Add(new(PetitionParagraphRole.Subheading, field.Kind));
            sections.AddRange(field.Removed.Select(value => new PetitionParagraph(PetitionParagraphRole.Body,
                Reference(1, value.Number, value.Page, value.Value))));
            sections.AddRange(field.Added.Select(value => new PetitionParagraph(PetitionParagraphRole.Body,
                Reference(2, value.Number, value.Page, value.Value))));
        }
        return sections;
    }

    private static List<PetitionParagraph> Draft(PetitionReview review)
    {
        var sections = new List<PetitionParagraph>
        {
            new(PetitionParagraphRole.Title, Message(ResearchMessages.PetitionDraftTitle)),
            new(PetitionParagraphRole.Body, Message(ResearchMessages.PetitionDraftNotice)),
            new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionDraftRecipient)),
            new(PetitionParagraphRole.Body, Message(ResearchMessages.PetitionDraftRecipientInput)),
            new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionDraftEvidence)),
        };
        sections.AddRange(review.RightLines.Where(line => !string.IsNullOrWhiteSpace(line.Text)).Take(DraftExcerptLimit)
            .Select(line => new PetitionParagraph(PetitionParagraphRole.Body,
                Reference(2, line.Number, line.Page, PetitionComparison.Fit(line.Text, DraftExcerptLength)))));
        sections.Add(new(PetitionParagraphRole.Heading, Message(ResearchMessages.PetitionDraftRequest)));
        sections.Add(new(PetitionParagraphRole.Body, Message(ResearchMessages.PetitionDraftRequestInput)));
        return sections;
    }

    private static string Reference(int source, int line, int? page, string text) => page is { } number
        ? Format(ResearchMessages.PetitionPageReference, source, number, line, text)
        : Format(ResearchMessages.PetitionLineReference, source, line, text);

    private static string Message(string key) => ResearchMessages.Get(key);
    private static string Format(string key, params object[] values) => string.Format(CultureInfo.InvariantCulture, Message(key), values);
}

internal enum PetitionParagraphRole { Title, Heading, Subheading, Body, Detail }
internal sealed record PetitionParagraph(PetitionParagraphRole Role, string Text);
internal sealed record PetitionPreview(string Kind, string Format, string Target, string PreviewSha256, PetitionSource[] Sources,
    PetitionParagraph[] Paragraphs, bool UntrustedContent);
