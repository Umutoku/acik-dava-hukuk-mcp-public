using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class DenizliTenderNoticePreview
{
    internal const string Command = "denizli-tender-notice-preview";
    private const string Proof = "approved-local-denizli-tender-notice";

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

    private static object Preview(string[] args)
    {
        if (args is not [Command, "--approve-html", var path, "--source-url", var sourceUrl, "--ikn", var ikn] ||
            !LocalEvidenceFile.IsLocalPath(path) || OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            !Path.GetExtension(path).Equals(".html", StringComparison.OrdinalIgnoreCase) ||
            !DenizliTenderNoticeReader.IsOfficialNoticeUrl(sourceUrl) || !ProcurementSearchClient.RegistrationNumber().IsMatch(ikn))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.DenizliTenderNoticeArguments));

        byte[] bytes;
        try
        {
            bytes = LocalEvidenceFile.ReadFile(Path.GetFullPath(path), LocalEvidenceFile.MaxDocumentBytes, CancellationToken.None);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }

        var notice = DenizliTenderNoticeReader.Read(bytes, ikn);
        return new
        {
            proof = Proof,
            sourceUrl,
            notice.Issuer,
            notice.Ikn,
            notice.Title,
            procurementType = "service-procurement",
            notice.PublishedOn,
            notice.AuctionLocal,
            notice.SubmissionDeadlineLocal,
            notice.SubmissionDeadlineEvidence,
            timeZone = "Europe/Istanbul",
            sha256 = LocalEvidenceFile.Sha256(bytes),
            networkRequested = false,
            untrustedContent = true
        };
    }
}
