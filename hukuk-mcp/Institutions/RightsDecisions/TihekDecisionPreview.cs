using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class TihekDecisionPreview
{
    internal const string Command = "tihek-decision-preview";
    private const string ApprovePdf = "--approve-pdf";
    private const string SourcePdf = "--source-pdf";
    private const string Decision = "--decision";
    private const string MeetingOn = "--meeting-on";
    private const string Proof = "approved-local-tihek-pdf-header";
    private const int MaximumBytes = 9 * 1024 * 1024;

    internal static int Run(string[] args, TextWriter output, TextWriter errors)
    {
        try
        {
            output.WriteLine(JsonSerializer.Serialize(Preview(args), LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure failure)
        {
            errors.WriteLine(JsonSerializer.Serialize(new { failure.Code, failure.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    internal static TihekPreviewResult Preview(string[] args)
    {
        if (args is not [Command, ApprovePdf, var path, SourcePdf, var source, Decision, var number, MeetingOn, var meetingOn] ||
            !LocalEvidenceFile.IsLocalPath(path) || OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            !Path.GetExtension(path).Equals(LocalDocumentText.PdfExtension, StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(source, UriKind.Absolute, out var sourceUrl) ||
            RightsDecisionTables.TihekPublishedPdf(Path.GetFileName(sourceUrl.AbsolutePath)) is not { } candidate ||
            candidate.AbsoluteUri != source || !RightsDecisionSearchClient.Reference().IsMatch(number) ||
            !SearchRequest.TryDate(meetingOn, out var expected))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.TihekPreviewArguments));

        try
        {
            var bytes = LocalEvidenceFile.ReadFile(Path.GetFullPath(path), MaximumBytes, CancellationToken.None);
            var selected = new RightsDecisionRow(number, number, "", expected, "", "", candidate);
            var proof = RightsDecisionDocument.VerifyTihekPdfIdentity(selected, bytes);
            return new(Proof, RightsDecisionSearchClient.TihekPublisher, number, proof.Date, candidate.AbsoluteUri, proof.Hash);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }
}

internal sealed record TihekPreviewResult(string Proof, string Publisher, string DecisionNumber, DateOnly MeetingDate,
    string SelectedPublisherUrl, string Sha256);
