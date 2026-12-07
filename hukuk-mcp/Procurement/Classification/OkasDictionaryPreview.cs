using System.Security.Cryptography;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class OkasDictionaryPreview
{
    internal const string Command = "okas-dictionary-preview";
    private const string ApprovePdf = "--approve-pdf";
    private const string Code = "--code";
    private const string PdfExtension = ".pdf";
    private const string Proof = "approved-local-sbu-okas-archive";
    private const string Publisher = "Sağlık Bilimleri Üniversitesi Strateji Geliştirme Daire Başkanlığı";
    private const string Source = "https://sbu.edu.tr/FileFolder/Dosyalar/eb408a43/2021_6/ortakkamualimlarisozlugu-74f81dc6.pdf";
    private const string ArchiveSha256 = "e99e91f72b287bf5336739e7a5e437d3d5f121a4097be0eb2d3ddeff81fde68f";
    private const int MaxBytes = 4 * 1024 * 1024;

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

    internal static OkasDictionaryResult Preview(string[] args)
    {
        if (args is not [Command, ApprovePdf, var path, Code, var code] ||
            !LocalEvidenceFile.IsLocalPath(path) || !Path.GetExtension(path).Equals(PdfExtension, StringComparison.OrdinalIgnoreCase) ||
            OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            code.Length is < 8 or > 10 || !code.All(char.IsAsciiDigit))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.OkasArchiveArguments));

        try
        {
            var bytes = LocalEvidenceFile.ReadFile(path, MaxBytes, CancellationToken.None);
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (hash != ArchiveSha256)
                throw OkasDictionaryPdf.Unverified();

            var item = OkasDictionaryPdf.Read(bytes, code);
            return new(Proof, code, item.Description, item.ProcurementKind, item.PhysicalPage, item.RowNumber,
                Publisher, Source, hash);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }
}

internal sealed record OkasDictionaryResult(string Proof, string Code, string Description, string ProcurementKind, int PhysicalPage,
    int RowNumber, string Publisher, string SourceUrl, string Sha256);
