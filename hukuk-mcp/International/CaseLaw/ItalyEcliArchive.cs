using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class ItalyEcliArchive
{
    private const string AnnualNamePrefix = "Cc_Opendata_Pronunce_";
    private const string ZipExtension = ".zip";
    private const string XmlExtension = ".xml";
    private const int MaxArchiveBytes = 128 * 1024 * 1024;
    private const int MaxAnnualArchiveBytes = 16 * 1024 * 1024;
    private const int MaxAnnualXmlBytes = 64 * 1024 * 1024;
    private const int MaxArchiveEntries = 64;
    private const int ZipDirectoryLimit = 16 * 1024;
    private const int ZipEndRecordSize = 22;
    private const uint ZipEndSignature = 0x06054B50;

    internal static byte[] ReadAnnualXml(string path, int year)
    {
        LocalEvidenceFile.RequireRegularPath(path);
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = OpenArchive(input, MaxArchiveBytes, MaxArchiveEntries);
        var annualName = AnnualNamePrefix + year.ToString(CultureInfo.InvariantCulture);
        var entries = archive.Entries;
        if (entries is [var xml] && AnnualXmlName().IsMatch(xml.FullName))
        {
            if (xml.FullName != annualName + XmlExtension)
                throw MissingYear();
            return ReadEntry(xml, MaxAnnualXmlBytes);
        }

        if (entries.Any(entry => !AnnualZipName().IsMatch(entry.FullName) || !IsRegularEntry(entry)) ||
            entries.Select(entry => entry.FullName).Distinct(StringComparer.Ordinal).Count() != entries.Count)
            throw Invalid();

        var annualArchive = entries.SingleOrDefault(entry => entry.FullName == annualName + ZipExtension);
        if (annualArchive is null)
            throw MissingYear();

        using var annualInput = new MemoryStream(ReadEntry(annualArchive, MaxAnnualArchiveBytes), writable: false);
        using var annualZip = OpenArchive(annualInput, MaxAnnualArchiveBytes, maxEntries: 1);
        if (annualZip.Entries is not [var annualXml] || annualXml.FullName != annualName + XmlExtension)
            throw Invalid();

        return ReadEntry(annualXml, MaxAnnualXmlBytes);
    }

    private static ZipArchive OpenArchive(Stream input, int maxBytes, int maxEntries)
    {
        if (input.Length < ZipEndRecordSize || input.Length > maxBytes)
            throw Invalid();

        // The publisher uses single-volume ZIPs without comments. Bound their directory
        // before ZipArchive can materialize a collection of attacker-controlled entries.
        Span<byte> end = stackalloc byte[ZipEndRecordSize];
        input.Seek(-ZipEndRecordSize, SeekOrigin.End);
        input.ReadExactly(end);
        var entriesOnDisk = BinaryPrimitives.ReadUInt16LittleEndian(end[8..]);
        var entries = BinaryPrimitives.ReadUInt16LittleEndian(end[10..]);
        var directorySize = BinaryPrimitives.ReadUInt32LittleEndian(end[12..]);
        var directoryOffset = BinaryPrimitives.ReadUInt32LittleEndian(end[16..]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(end) != ZipEndSignature ||
            BinaryPrimitives.ReadUInt32LittleEndian(end[4..]) != 0 ||
            BinaryPrimitives.ReadUInt16LittleEndian(end[20..]) != 0 ||
            entries is < 1 || entries > maxEntries || entriesOnDisk != entries ||
            directorySize is 0 or > ZipDirectoryLimit ||
            (long)directoryOffset + directorySize != input.Length - ZipEndRecordSize)
            throw Invalid();

        input.Position = 0;
        return new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry, int maxBytes)
    {
        if (!IsRegularEntry(entry) || entry.Length <= 0 || entry.Length > maxBytes)
            throw Invalid();

        using var stream = entry.Open();
        var bytes = new byte[entry.Length];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1 || ~ArchiveCrc32.Append(ArchiveCrc32.Initial, bytes) != entry.Crc32)
            throw Invalid();
        return bytes;
    }

    private static bool IsRegularEntry(ZipArchiveEntry entry) =>
        (entry.ExternalAttributes & (int)(FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) == 0 &&
        ((entry.ExternalAttributes >> 16) & 0xF000) is 0 or 0x8000;

    internal static ResearchFailure Invalid() =>
        new("invalid-italy-ecli-archive", ResearchMessages.Get(ResearchMessages.ItalyEcliArchiveInvalid));

    private static ResearchFailure MissingYear() =>
        new("missing-italy-ecli-year", ResearchMessages.Get(ResearchMessages.ItalyEcliArchiveMissingYear));

    [GeneratedRegex("\\A" + AnnualNamePrefix + "[0-9]{4}\\.zip\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex AnnualZipName();

    [GeneratedRegex("\\A" + AnnualNamePrefix + "[0-9]{4}\\.xml\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex AnnualXmlName();
}
