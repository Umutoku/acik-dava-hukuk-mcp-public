using System.IO.Compression;
using System.Text;

namespace AcikDava.HukukMcp;

internal static class IskurArchiveDocument
{
    internal static readonly Uri Address = new("https://" + OfficialBudgetHosts.IskurPortal +
        "/medya/zeobqn2x/yururlukten-kaldirilan-mevzuat-2.zip");
    internal const string Media = "application/x-zip-compressed";
    internal const string EntryPath = "yururlukten-kaldirilan-mevzuat/Yürürlükten Kaldırılan Mevzuat/" +
        "Genelge Değişikliği Hk_Ek_Aktif İşgücü Hizmetlerinin Yürütülmesine İlişkin Usul ve Esaslar Hakkında Genelge (2024_1).pdf.pdf";
    internal const int ArchiveLimit = 12 * 1024 * 1024;
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(75);
    private const int EntryLimit = 256;
    private const int PdfLimit = 8 * 1024 * 1024;
    private static readonly Encoding PublisherZipEncoding = CodePagesEncodingProvider.Instance.GetEncoding(857)!;

    internal static async Task<byte[]> ReadPdf(byte[] bytes, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        try
        {
            using var archive = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read,
                leaveOpen: false, PublisherZipEncoding);
            if (archive.Entries.Count > EntryLimit)
                throw LaborStandardsSearchClient.Changed();
            var matches = archive.Entries.Where(entry => entry.FullName == EntryPath).Take(2).ToArray();
            if (matches is not [var pdf] || pdf.Length is <= 0 or > PdfLimit)
                throw LaborStandardsSearchClient.Unverified();

            // Read only the named entry in memory. No ZIP member is written to disk.
            await using var stream = pdf.Open();
            var document = new byte[(int)pdf.Length];
            await stream.ReadExactlyAsync(document, cancellation);
            if (stream.ReadByte() != -1)
                throw LaborStandardsSearchClient.Unverified();
            return document;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or NotSupportedException)
        {
            throw LaborStandardsSearchClient.Unverified();
        }
    }
}
