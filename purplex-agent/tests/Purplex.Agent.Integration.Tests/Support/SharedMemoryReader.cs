using System.Buffers.Binary;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace Purplex.Agent.Integration.Tests.Support;

/// <summary>읽는 쪽 절차 BR-10을 시험 안에서 그대로 따르는 리더. 구현과 독립으로 FNV-1a를 직접 계산한다.</summary>
internal sealed class SharedMemoryReader : IDisposable
{
    private const int HeaderSize = 128;
    private const int SlotCapacity = 1048576;

    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;

    public SharedMemoryReader(string name)
    {
        _file = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read);
        _view = _file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
    }

    public enum Kind
    {
        NoDocument,
        Unchanged,
        Document,
        Rejected,
        NextCycle,
    }

    public ulong Sequence => _view.ReadUInt64(16);

    public byte[] Snapshot(int length)
    {
        var bytes = new byte[Math.Min(length, (int)_view.Capacity)];
        _view.ReadArray(0, bytes, 0, bytes.Length);
        return bytes;
    }

    public ReadOutcome Read(ulong lastSequence)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var sequence = _view.ReadUInt64(16);
            if (sequence == 0)
            {
                return new ReadOutcome(Kind.NoDocument, 0, []);
            }

            if (sequence == lastSequence)
            {
                return new ReadOutcome(Kind.Unchanged, sequence, []);
            }

            var header = new byte[HeaderSize];
            _view.ReadArray(0, header, 0, HeaderSize);
            if (Encoding.ASCII.GetString(header, 0, 8) != "PXRULMEM"
                || BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8)) != 1
                || BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12)) != SlotCapacity)
            {
                if (SequenceChanged(sequence))
                {
                    continue;
                }

                return new ReadOutcome(Kind.Rejected, sequence, []);
            }

            var slot = (int)(sequence % 2);
            var info = header.AsSpan(32 + (32 * slot), 32);
            var length = BinaryPrimitives.ReadUInt64LittleEndian(info[8..]);
            if (BinaryPrimitives.ReadUInt64LittleEndian(info) != sequence || length is < 1 or > SlotCapacity
                || BinaryPrimitives.ReadUInt32LittleEndian(info[24..]) < 1)
            {
                if (SequenceChanged(sequence))
                {
                    continue;
                }

                return new ReadOutcome(Kind.Rejected, sequence, []);
            }

            var document = new byte[length];
            _view.ReadArray(HeaderSize + (slot * (long)SlotCapacity), document, 0, document.Length);
            Thread.MemoryBarrier();
            if (_view.ReadUInt64(16) != sequence)
            {
                continue;
            }

            var expected = BinaryPrimitives.ReadUInt64LittleEndian(info[16..]);
            return Fnv(document) == expected
                ? new ReadOutcome(Kind.Document, sequence, document)
                : new ReadOutcome(Kind.Rejected, sequence, []);
        }

        return new ReadOutcome(Kind.NextCycle, 0, []);
    }

    // BR-11a: 3, 4단계에서 틀렸으면 거부하기 전에 일련번호를 한 번 더 읽고, 달라졌으면 6단계의 재시도로 처리한다.
    private bool SequenceChanged(ulong seen)
    {
        Thread.MemoryBarrier();
        return _view.ReadUInt64(16) != seen;
    }

    public void Dispose()
    {
        _view.Dispose();
        _file.Dispose();
    }

    private static ulong Fnv(byte[] bytes)
    {
        var hash = 0xcbf29ce484222325UL;
        foreach (var value in bytes)
        {
            hash = (hash ^ value) * 0x100000001b3UL;
        }

        return hash;
    }

    internal sealed record ReadOutcome(Kind Kind, ulong Sequence, byte[] Document);
}
