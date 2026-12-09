using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class CesmeTenderNoticePreview
{
    internal const string Command = "cesme-tender-notice-preview";
    private const string Proof = "approved-local-cesme-tender-notice";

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
        if (args is not [Command, "--approve-html", var path, "--source-url", var sourceUrl] ||
            !LocalEvidenceFile.IsLocalPath(path) || OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            !Path.GetExtension(path).Equals(".html", StringComparison.OrdinalIgnoreCase) ||
            CesmeTenderNoticeReader.NoticeId(sourceUrl) is not { } id)
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.CesmeTenderNoticeArguments));

        byte[] bytes;
        try
        {
            bytes = LocalEvidenceFile.ReadFile(Path.GetFullPath(path), LocalEvidenceFile.MaxDocumentBytes, CancellationToken.None);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }

        var notice = CesmeTenderNoticeReader.Read(bytes, sourceUrl, id);
        return new
        {
            proof = Proof,
            sourceUrl,
            notice.Issuer,
            notice.NoticeId,
            notice.NoticeKind,
            notice.Department,
            notice.AuctionLocal,
            notice.DocumentDeadlineLocal,
            notice.DocumentDeadlineEvidence,
            timeZone = "Europe/Istanbul",
            sha256 = LocalEvidenceFile.Sha256(bytes),
            networkRequested = false,
            untrustedContent = true
        };
    }
}
