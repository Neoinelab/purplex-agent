using System.Buffers.Binary;

namespace Purplex.Agent.Core.Wal;

/// <summary>진행 위치 파일 read-position.bin 28바이트(PIPE-001 4.4절).</summary>
public static class WalPositionFile
{
    public const string FileName = "read-position.bin";
    public const int Size = 28;

    private const ushort Version = 1;

    private static ReadOnlySpan<byte> Magic => "PXRP"u8;

    public static byte[] Build(WalPosition position)
    {
        var bytes = new byte[Size];
        Magic.CopyTo(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4), Version);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(8), position.Segment);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(16), position.Offset);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24), WalCrc32.Compute(bytes.AsSpan(0, 24)));
        return bytes;
    }

    /// <summary>표시·버전·CRC가 모두 맞으면 참(BR-33).</summary>
    public static bool TryRead(ReadOnlySpan<byte> bytes, out WalPosition position)
    {
        position = default;
        if (bytes.Length != Size || !bytes[..4].SequenceEqual(Magic) || BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]) != Version)
        {
            return false;
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes[24..]) != WalCrc32.Compute(bytes[..24]))
        {
            return false;
        }

        position = new WalPosition(BinaryPrimitives.ReadInt64LittleEndian(bytes[8..]), BinaryPrimitives.ReadInt64LittleEndian(bytes[16..]));
        return true;
    }
}
