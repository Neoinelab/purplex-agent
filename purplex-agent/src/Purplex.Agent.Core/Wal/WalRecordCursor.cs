using System.Buffers.Binary;

namespace Purplex.Agent.Core.Wal;

internal enum WalRecordKind
{
    Record,
    Skipped,
    Torn,
    End,
}

/// <summary>레코드 하나, 건너뛴 깨진 구간, 파일 끝에서 잘린 레코드, 또는 읽을 것 없음.</summary>
internal readonly record struct WalRecordStep(WalRecordKind Kind, long Start, long Length, WalRecordHead Head, byte[]? Piece)
{
    public long End => Start + Length;
}

/// <summary>
/// 세그먼트 파일에서 레코드를 차례로 읽는다(PIPE-001 BR-20). 네 가지 확인이 하나라도 틀리면 한 바이트씩 앞으로 가며 다음 레코드를 찾는다.
/// 읽기는 알려 준 끝 위치(limit)까지만 한다. 그 뒤는 쓰는 중이라 바뀔 수 있기 때문이다(BR-24).
/// </summary>
internal sealed class WalRecordCursor : IDisposable
{
    // 가장 큰 레코드(65,535바이트)를 여러 개 담을 수 있는 크기.
    private const int BufferSize = 1 << 18;

    private readonly Stream _stream;
    private readonly byte[] _buffer = new byte[BufferSize];
    private long _bufferStart;
    private int _bufferLength;

    public WalRecordCursor(Stream stream, long start)
    {
        _stream = stream;
        Offset = start;
        _bufferStart = start;
    }

    private enum Probe
    {
        Valid,
        Invalid,
        Short,
    }

    public long Offset { get; private set; }

    /// <summary>final이 거짓이면 끝의 모자란 레코드를 아직 쓰는 중으로 보고 기다린다.</summary>
    public WalRecordStep Next(long limit, bool final)
    {
        long? skipStart = null;
        var position = Offset;
        while (position < limit)
        {
            var (probe, head, length) = Check(position, limit);
            if (probe == Probe.Valid)
            {
                if (skipStart is { } start)
                {
                    Offset = position;
                    return new WalRecordStep(WalRecordKind.Skipped, start, position - start, default, null);
                }

                var total = WalRecords.Overhead + length;
                var piece = _buffer.AsSpan((int)(position - _bufferStart) + WalRecords.HeaderSize, length).ToArray();
                Offset = position + total;
                return new WalRecordStep(WalRecordKind.Record, position, total, head, piece);
            }

            if (probe == Probe.Short && skipStart is null)
            {
                if (!final)
                {
                    return new WalRecordStep(WalRecordKind.End, position, 0, default, null);
                }

                Offset = limit;
                return new WalRecordStep(WalRecordKind.Torn, position, limit - position, default, null);
            }

            skipStart ??= position;
            position++;
        }

        if (skipStart is { } tail)
        {
            Offset = limit;
            return new WalRecordStep(WalRecordKind.Skipped, tail, limit - tail, default, null);
        }

        return new WalRecordStep(WalRecordKind.End, Offset, 0, default, null);
    }

    public void Dispose() => _stream.Dispose();

    private (Probe Result, WalRecordHead Head, int Length) Check(long position, long limit)
    {
        var available = limit - position;
        var headerBytes = Load(position, (int)Math.Min(available, WalRecords.HeaderSize), limit);
        if (available < WalRecords.HeaderSize)
        {
            var prefix = (int)Math.Min(headerBytes.Length, 4);
            return (headerBytes[..prefix].SequenceEqual(WalRecords.Magic[..prefix]) ? Probe.Short : Probe.Invalid, default, 0);
        }

        if (!WalRecordHead.TryRead(headerBytes, out var head, out var length))
        {
            return (Probe.Invalid, head, length);
        }

        var total = WalRecords.Overhead + length;
        if (total > available)
        {
            return (Probe.Short, head, length);
        }

        var record = Load(position, total, limit);
        if (record.Length < total)
        {
            return (Probe.Short, head, length);
        }

        var stored = BinaryPrimitives.ReadUInt32LittleEndian(record[(total - 4)..]);
        return (stored == WalCrc32.Compute(record[..(total - 4)]) ? Probe.Valid : Probe.Invalid, head, length);
    }

    /// <summary>[position, position + count) 바이트를 버퍼에 두고 돌려준다. 파일이 짧으면 있는 만큼만 돌려준다.</summary>
    private ReadOnlySpan<byte> Load(long position, int count, long limit)
    {
        var bufferEnd = _bufferStart + _bufferLength;
        if (position < _bufferStart || position > bufferEnd)
        {
            _bufferStart = position;
            _bufferLength = 0;
        }
        else if (position + count > bufferEnd)
        {
            var shift = (int)(position - _bufferStart);
            Buffer.BlockCopy(_buffer, shift, _buffer, 0, _bufferLength - shift);
            _bufferLength -= shift;
            _bufferStart = position;
        }

        Fill(position + count, limit);
        var offset = (int)(position - _bufferStart);
        return _buffer.AsSpan(offset, (int)Math.Min(count, _bufferLength - offset));
    }

    private void Fill(long wanted, long limit)
    {
        _stream.Position = _bufferStart + _bufferLength;
        while (_bufferStart + _bufferLength < wanted)
        {
            var room = (int)Math.Min(BufferSize - _bufferLength, limit - (_bufferStart + _bufferLength));
            if (room <= 0)
            {
                return;
            }

            var read = _stream.Read(_buffer, _bufferLength, room);
            if (read == 0)
            {
                return;
            }

            _bufferLength += read;
        }
    }
}
