using System.Buffers.Binary;
using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;

namespace AcikDava.HukukMcp;

internal enum DilaArchiveKind { Legi, Cass }

internal sealed record DilaArchiveOrigin(string FileName, DateTime ReleaseTimestamp, string DownloadUrl);

internal sealed class DilaTarArchive : IDisposable
{
    private const long MaxCompressedBytes = 2L * 1024 * 1024 * 1024;
    private const long MaxExpandedBytes = 16L * 1024 * 1024 * 1024;
    private const int MaxEntries = 5_000_000;
    private const long MaxLegiStockExpandedBytes = 24L * 1024 * 1024 * 1024;
    private const int MaxLegiStockEntries = 8_000_000;
    private const int GzipTrailerBytes = 2 * sizeof(uint);
    private const string Extension = ".tar.gz";
    private const string TimestampFormat = "yyyyMMdd-HHmmss";
    private const string LegiDailyPrefix = "LEGI_";
    private const string LegiStockPrefix = "Freemium_legi_global_";
    private const string CassDailyPrefix = "CASS_";
    private const string CassStockPrefix = "Freemium_cass_global_";
    private readonly FileStream input;
    private readonly DilaArchiveKind kind;
    private readonly bool isLegiStock;

    internal string FileName { get; }
    internal DateTime ReleaseTimestamp { get; }

    internal DilaTarArchive(string path, DilaArchiveKind kind)
    {
        this.kind = kind;
        FileName = Path.GetFileName(path);
        var prefixes = kind == DilaArchiveKind.Legi ? (Daily: LegiDailyPrefix, Stock: LegiStockPrefix)
            : (Daily: CassDailyPrefix, Stock: CassStockPrefix);
        var prefix = FileName.StartsWith(prefixes.Daily, StringComparison.Ordinal) ? prefixes.Daily : prefixes.Stock;
        if (!IsApprovedPath(path, Extension) || !FileName.StartsWith(prefix, StringComparison.Ordinal) ||
            !DateTime.TryParseExact(FileName.AsSpan(prefix.Length, FileName.Length - prefix.Length - Extension.Length),
                TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(kind == DilaArchiveKind.Legi
                ? ResearchMessages.LegiArguments : ResearchMessages.DilaCassPreviewArguments));
        ReleaseTimestamp = timestamp;
        isLegiStock = kind == DilaArchiveKind.Legi && prefix == LegiStockPrefix;
        LocalEvidenceFile.RequireRegularPath(path);
        input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length is <= GzipTrailerBytes or > MaxCompressedBytes)
        {
            input.Dispose();
            throw InvalidArchive(kind);
        }
    }

    internal byte[]? ReadXml(string id, int maximumBytes)
    {
        try { return ReadMember(id + ".xml", maximumBytes); }
        catch (Exception error) when (error is IOException or InvalidDataException or NotSupportedException or FormatException or OverflowException)
        {
            throw InvalidArchive(kind);
        }
    }

    private byte[]? ReadMember(string fileName, int maximumBytes)
    {
        Span<byte> trailer = stackalloc byte[GzipTrailerBytes];
        input.Seek(-GzipTrailerBytes, SeekOrigin.End);
        input.ReadExactly(trailer);
        input.Position = 0;
        using var gzip = new GZipStream(input, CompressionMode.Decompress, leaveOpen: true);
        using var bounded = new ExpandedStream(gzip, kind, isLegiStock ? MaxLegiStockExpandedBytes : MaxExpandedBytes);
        using var archive = new TarReader(bounded, leaveOpen: true);
        var entryLimit = isLegiStock ? MaxLegiStockEntries : MaxEntries;
        byte[]? result = null;
        var count = 0;
        while (archive.GetNextEntry(copyData: false) is { } entry)
        {
            if (++count > entryLimit)
                throw InvalidArchive(kind);
            var name = entry.Name;
            var leaf = name.AsSpan(name.LastIndexOfAny(['/', '\\']) + 1);
            if (!leaf.Equals(fileName, StringComparison.Ordinal))
                continue;

            if (result is not null || !IsRegularMember(name) ||
                entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) ||
                entry.Length <= 0 || entry.Length > maximumBytes || entry.DataStream is not { } data)
                throw InvalidArchive(kind);
            result = new byte[entry.Length];
            data.ReadExactly(result);
        }

        // The TAR end marker can survive a truncated gzip. Check the DILA member's trailer explicitly.
        if (count == 0)
            throw InvalidArchive(kind);
        Span<byte> padding = stackalloc byte[4096];
        var read = bounded.Read(padding);
        while (read != 0)
        {
            if (padding[..read].ContainsAnyExcept((byte)0))
                throw InvalidArchive(kind);
            read = bounded.Read(padding);
        }
        if (bounded.Crc != BinaryPrimitives.ReadUInt32LittleEndian(trailer) ||
            bounded.SizeModulo32 != BinaryPrimitives.ReadUInt32LittleEndian(trailer[sizeof(uint)..]))
            throw InvalidArchive(kind);
        return result;
    }

    private static bool IsRegularMember(string name)
    {
        if (name.StartsWith("./", StringComparison.Ordinal))
            name = name[2..];
        return name.Length <= 512 && !name.AsSpan().ContainsAny('\\', ':', '\0') &&
            name.Split('/').All(segment => segment.Length > 0 && segment is not ("." or ".."));
    }

    internal static bool IsApprovedPath(string path, string extension) => LocalEvidenceFile.IsLocalPath(path) &&
        path.EndsWith(extension, StringComparison.OrdinalIgnoreCase) &&
        (!OperatingSystem.IsWindows() || !path.AsSpan(3).Contains(':'));

    private static ResearchFailure InvalidArchive(DilaArchiveKind kind) => kind == DilaArchiveKind.Legi
        ? new("invalid-legi-archive", ResearchMessages.Get(ResearchMessages.LegiInvalidArchive))
        : new("invalid-cass-archive", ResearchMessages.Get(ResearchMessages.DilaCassInvalidArchive));

    public void Dispose() => input.Dispose();

    private sealed class ExpandedStream(Stream input, DilaArchiveKind kind, long maximumBytes) : Stream
    {
        private readonly long limit = maximumBytes;
        private long remaining = maximumBytes;
        private uint crcState = ArchiveCrc32.Initial;

        internal uint Crc => ~crcState;
        internal uint SizeModulo32 => unchecked((uint)(limit - remaining));

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (buffer.IsEmpty)
                return 0;
            if (remaining == 0)
            {
                if (input.ReadByte() != -1)
                    throw InvalidArchive(kind);
                return 0;
            }
            var read = input.Read(buffer[..(int)Math.Min(buffer.Length, remaining)]);
            remaining -= read;
            crcState = ArchiveCrc32.Append(crcState, buffer[..read]);
            return read;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
