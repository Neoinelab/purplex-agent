using System.Buffers.Binary;
using System.Globalization;

namespace Purplex.Agent.Core.Wal;

/// <summary>세그먼트 파일 이름(segment-00000001.wal)과 머리말 16바이트(PIPE-001 4.3절).</summary>
public static class WalSegmentHeader
{
    public const int Size = 16;
    public const ushort Version = 1;

    private const string Prefix = "segment-";
    private const string Suffix = ".wal";

    internal static ReadOnlySpan<byte> Magic => "PXWL"u8;

    public static string FileName(long number) => Prefix + number.ToString("D8", CultureInfo.InvariantCulture) + Suffix;

    public static byte[] Build(long number)
    {
        var header = new byte[Size];
        Magic.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(4), Version);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(8), (ulong)number);
        return header;
    }

    /// <summary>세그먼트 파일 이름이면 번호, 아니면 null.</summary>
    public static long? NumberOf(string name)
    {
        if (!name.StartsWith(Prefix, StringComparison.Ordinal) || !name.EndsWith(Suffix, StringComparison.Ordinal))
        {
            return null;
        }

        var digits = name.AsSpan(Prefix.Length, name.Length - Prefix.Length - Suffix.Length);
        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0 ? number : null;
    }

    internal static bool HasMagic(ReadOnlySpan<byte> header) => header.Length >= Size && header[..4].SequenceEqual(Magic);

    internal static int VersionOf(ReadOnlySpan<byte> header) => BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
}
