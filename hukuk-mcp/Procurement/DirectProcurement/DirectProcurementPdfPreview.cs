using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal static class DirectProcurementPdfPreview
{
    internal const string Command = "ekap-direct-procurement-preview";
    private const string ApprovePdf = "--approve-pdf";
    private const string Registration = "--dtn";
    private const string CoverProof = "approved-local-ekap-direct-procurement-cover";
    private const string ResultProof = "approved-local-ekap-direct-procurement-result";
    private const int MaximumBytes = 8 * 1024 * 1024;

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

    private static DirectProcurementPdfResult Preview(string[] args)
    {
        if (args is not [Command, ApprovePdf, var path, Registration, var dtn] ||
            !LocalEvidenceFile.IsLocalPath(path) || OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            !Path.GetExtension(path).Equals(LocalDocumentText.PdfExtension, StringComparison.OrdinalIgnoreCase) ||
            !MebDirectProcurementClient.IsRegistration(dtn))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.DirectProcurementPdfArguments));

        byte[] bytes;
        try
        {
            bytes = LocalEvidenceFile.ReadFile(Path.GetFullPath(path), MaximumBytes, CancellationToken.None);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }

        var notice = DirectProcurementPdfEvidence.Read(bytes, dtn);
        var proof = notice.NoticeType == MebDirectProcurementClient.ResultAnnouncement ? ResultProof : CoverProof;
        return new(proof, notice.Dtn, 1, notice.NoticeType, notice.OkasCodes, notice.SubmissionDeadlineLocal,
            Convert.ToHexStringLower(SHA256.HashData(bytes)), notice.ProcurementDateLocal);
    }
}

internal sealed record DirectProcurementPdfResult(string Proof, string Dtn, int PdfPage, string NoticeType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? OkasCodes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? SubmissionDeadlineLocal,
    string Sha256,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? ProcurementDateLocal);
