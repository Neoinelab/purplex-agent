using System.Buffers.Binary;

namespace Purplex.Agent.Core.Offsets;

/// <summary>PE 해석 중 파일 바이트가 약속과 다를 때 던진다. <see cref="PeImageReader"/> 안에서만 잡는다.</summary>
internal sealed class PeFormatException : Exception
{
    public PeFormatException(string message)
        : base(message)
    {
    }
}

/// <summary>범위를 확인하며 읽는 바이트 창구. 믿을 수 없는 파일이라 모든 읽기가 범위를 먼저 본다.</summary>
internal sealed class PeBytes
{
    private readonly byte[] _data;

    public PeBytes(byte[] data)
    {
        _data = data;
    }

    public int Length => _data.Length;

    public ushort U16(long offset) => BinaryPrimitives.ReadUInt16LittleEndian(Slice(offset, 2));

    public uint U32(long offset) => BinaryPrimitives.ReadUInt32LittleEndian(Slice(offset, 4));

    public ReadOnlySpan<byte> Slice(long offset, int length)
    {
        if (offset < 0 || length < 0 || offset + length > _data.Length)
        {
            throw new PeFormatException("파일 범위를 벗어났습니다");
        }

        return _data.AsSpan((int)offset, length);
    }

    /// <summary>NUL로 끝나는 ASCII 글자. 끝을 찾지 못하면 형식 오류다.</summary>
    public string AsciiZ(long offset)
    {
        if (offset < 0 || offset >= _data.Length)
        {
            throw new PeFormatException("글자 위치가 범위를 벗어났습니다");
        }

        var tail = _data.AsSpan((int)offset);
        var end = tail.IndexOf((byte)0);
        if (end < 0)
        {
            throw new PeFormatException("글자 끝이 없습니다");
        }

        return System.Text.Encoding.ASCII.GetString(tail[..end]);
    }
}
