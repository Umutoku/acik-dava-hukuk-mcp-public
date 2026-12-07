using System.Security.Cryptography;
using System.Text.Json;
using static AcikDava.HukukMcp.TurkPatentBulletinCover;

namespace AcikDava.HukukMcp;

internal static class TurkPatentBulletinPreview
{
    internal const string Command = "turkpatent-bulletin-preview";
    private const string ApprovePdf = "--approve-pdf";
    private const string Series = "--series";
    private const string Issue = "--issue";
    private const string PublishedOn = "--published-on";
    private const string PdfExtension = ".pdf";
    private const string Proof = "approved-local-bulletin-cover";
    private const int MaximumBytes = 512 * 1024 * 1024;

    internal static int Run(string[] args, TextWriter output, TextWriter errors)
    {
        try
        {
            var result = Preview(args);
            output.WriteLine(JsonSerializer.Serialize(result, LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure error)
        {
            errors.WriteLine(JsonSerializer.Serialize(new { error.Code, error.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    internal static TurkPatentBulletinCoverResult Preview(string[] args)
    {
        if (args is not [Command, ApprovePdf, var path, Series, var series, Issue, var issue, PublishedOn, var publishedOn] ||
            !LocalEvidenceFile.IsLocalPath(path) || !Path.GetExtension(path).Equals(PdfExtension, StringComparison.OrdinalIgnoreCase) ||
            OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            series is not (TrademarkSeries or DesignSeries) || !IndustryPublicationQuery.IsNumber(issue) || issue.Contains('/') ||
            !SearchRequest.TryDate(publishedOn, out var date))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.TurkPatentBulletinArguments));

        try
        {
            var approvedPath = Path.GetFullPath(path);
            LocalEvidenceFile.RequireRegularPath(approvedPath);
            using var stream = new FileStream(approvedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024);
            var length = stream.Length;
            if (length is <= 0 or > MaximumBytes)
                throw new ResearchFailure("too-large", ResearchMessages.Get(ResearchMessages.TurkPatentBulletinFileSize));

            Verify(stream, series, issue, date);
            stream.Position = 0;
            var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            if (stream.Length != length || stream.Position != length)
                throw LocalEvidenceFile.Unavailable();
            LocalEvidenceFile.RequireRegularPath(approvedPath);
            return new(Proof, series, issue, date, length, hash, IndustryPublicationSeries.PatentIndex);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }
}

internal sealed record TurkPatentBulletinCoverResult(string Proof, string Series, string Issue, DateOnly PublishedOn,
    long FileBytes, string Sha256, string PublisherArchive);
