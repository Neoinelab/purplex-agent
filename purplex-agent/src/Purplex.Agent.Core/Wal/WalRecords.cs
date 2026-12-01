using System.Buffers.Binary;

namespace Purplex.Agent.Core.Wal;

/// <summary>WAL 문서를 레코드로 나눈다(PIPE-001 BR-17·BR-18, 4.3절). 레코드는 머리말 20바이트 + 조각 + CRC-32 4바이트다.</summary>
public static class WalRecords
{
    public const int HeaderSize = 20;
    public const int Overhead = 24;
    public const int MaxPieceLength = 65_511;
    public const int MaxPieces = 65_535;

    internal static ReadOnlySpan<byte> Magic => "PXRC"u8;

    /// <summary>조각 수가 65,535를 넘으면 null이다. 조각 수를 2바이트로 적기 때문이다.</summary>
    public static IReadOnlyList<byte[]>? Split(ReadOnlySpan<byte> document, long serial, int maxRecordBytes)
    {
        if (document.IsEmpty)
        {
            throw new ArgumentException("빈 문서는 나눌 수 없습니다.", nameof(document));
        }

        var pieceLength = Math.Min(maxRecordBytes - Overhead, MaxPieceLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(pieceLength, 1, nameof(maxRecordBytes));
        var count = (int)(((long)document.Length + pieceLength - 1) / pieceLength);
        if (count > MaxPieces)
        {
            return null;
        }

        var records = new byte[count][];
        for (var index = 0; index < count; index++)
        {
            var start = index * pieceLength;
            records[index] = Build(document.Slice(start, Math.Min(pieceLength, document.Length - start)), new WalRecordHead(serial, index, count));
        }

        return records;
    }

    private static byte[] Build(ReadOnlySpan<byte> piece, WalRecordHead head)
    {
        var record = new byte[Overhead + piece.Length];
        Magic.CopyTo(record);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(4), (ushort)piece.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(6), (ushort)head.Index);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8), (ushort)head.Count);
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(12), head.Serial);
        piece.CopyTo(record.AsSpan(HeaderSize));
        var crc = WalCrc32.Compute(record.AsSpan(0, HeaderSize + piece.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(HeaderSize + piece.Length), crc);
        return record;
    }
}

/// <summary>레코드 머리말의 이벤트 일련번호, 조각 번호, 조각 수.</summary>
internal readonly record struct WalRecordHead(long Serial, int Index, int Count)
{
    /// <summary>BR-20의 1~3번 확인(표시, 조각 길이, 조각 번호·수). 조각 길이는 확인이 실패해도 읽은 값을 돌려준다.</summary>
    public static bool TryRead(ReadOnlySpan<byte> header, out WalRecordHead head, out int length)
    {
        head = default;
        length = 0;
        if (header.Length < WalRecords.HeaderSize || !header[..4].SequenceEqual(WalRecords.Magic))
        {
            return false;
        }

        length = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
        int index = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(header[8..]);
        head = new WalRecordHead(BinaryPrimitives.ReadInt64LittleEndian(header[12..]), index, count);
        return length is >= 1 and <= WalRecords.MaxPieceLength && count >= 1 && index < count;
    }
}
