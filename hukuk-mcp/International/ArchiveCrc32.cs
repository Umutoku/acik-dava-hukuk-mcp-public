using System.Buffers.Binary;

namespace AcikDava.HukukMcp;

internal static class ArchiveCrc32
{
    internal const uint Initial = uint.MaxValue;
    private const uint Polynomial = 0xEDB88320;
    private const int TableWidth = 256;
    private const int BytesPerBlock = 2 * sizeof(uint);
    private static readonly uint[] Table = BuildTable();

    internal static uint Append(uint state, ReadOnlySpan<byte> bytes)
    {
        // Slice by eight so the large TAR stream does not incur one dependent lookup per byte.
        while (bytes.Length >= BytesPerBlock)
        {
            var first = BinaryPrimitives.ReadUInt32LittleEndian(bytes) ^ state;
            var second = BinaryPrimitives.ReadUInt32LittleEndian(bytes[sizeof(uint)..]);
            state = Fold(first, 4 * TableWidth) ^ Fold(second, 0);
            bytes = bytes[BytesPerBlock..];
        }

        foreach (var value in bytes)
            state = (state >> 8) ^ Table[(byte)(state ^ value)];
        return state;
    }

    private static uint Fold(uint word, int offset) =>
        Table[offset + 3 * TableWidth + (byte)word] ^
        Table[offset + 2 * TableWidth + (byte)(word >> 8)] ^
        Table[offset + TableWidth + (byte)(word >> 16)] ^
        Table[offset + (byte)(word >> 24)];

    private static uint[] BuildTable()
    {
        var table = new uint[BytesPerBlock * TableWidth];
        for (uint value = 0; value < TableWidth; value++)
        {
            var entry = value;
            for (var bit = 0; bit < 8; bit++)
                entry = (entry & 1) == 0 ? entry >> 1 : (entry >> 1) ^ Polynomial;
            table[value] = entry;
        }

        for (var offset = TableWidth; offset < table.Length; offset += TableWidth)
        {
            for (var value = 0; value < TableWidth; value++)
            {
                var previous = table[offset - TableWidth + value];
                table[offset + value] = (previous >> 8) ^ table[(byte)previous];
            }
        }

        return table;
    }
}
