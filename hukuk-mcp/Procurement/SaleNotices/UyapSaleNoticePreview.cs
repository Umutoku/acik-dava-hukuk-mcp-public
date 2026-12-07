using System.Security.Cryptography;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class UyapSaleNoticePreview
{
    internal const string Command = "uyap-sale-notice-preview";
    private const string ApprovePdf = "--approve-pdf";
    private const string Issuer = "--issuer";
    private const string Case = "--case";
    private const string Proof = "approved-local-uyap-sale-notice-header";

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

    internal static UyapSaleNoticeResult Preview(string[] args)
    {
        if (args is not [Command, ApprovePdf, var path, Issuer, var issuer, Case, var caseNumber] ||
            !LocalEvidenceFile.IsLocalPath(path) || OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            !Path.GetExtension(path).Equals(LocalDocumentText.PdfExtension, StringComparison.OrdinalIgnoreCase) ||
            !UyapSaleNoticeEvidence.IsIssuer(issuer) || !UyapSaleNoticeEvidence.IsCaseNumber(caseNumber))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.UyapSalePreviewArguments));

        byte[] bytes;
        try
        {
            bytes = LocalEvidenceFile.ReadFile(Path.GetFullPath(path), LocalEvidenceFile.MaxDocumentBytes, CancellationToken.None);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }

        var evidence = UyapSaleNoticeEvidence.Read(bytes, issuer, caseNumber);
        return new(Proof, 53, evidence.Issuer, caseNumber, evidence.Windows, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }
}

internal sealed record UyapSaleNoticeResult(string Proof, int FormNumber, string Issuer, string CaseNumber,
    UyapSaleAuctionWindow[] AuctionWindows, string Sha256);
