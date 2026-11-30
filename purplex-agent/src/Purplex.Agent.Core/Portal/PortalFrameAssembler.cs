using System.Buffers;

namespace Purplex.Agent.Core.Portal;

public enum PortalAssemblyState
{
    Incomplete,
    Complete,
    TooLarge,
}

public sealed record PortalAssembly(PortalAssemblyState State, byte[]? Bytes);

/// <summary>여러 프레임으로 온 메시지를 모아 크기를 센다(BR-33). 한 연결의 받기 루프 하나만 쓴다.</summary>
public sealed class PortalFrameAssembler
{
    public const int MaxMessageBytes = 10485760;

    private readonly ArrayBufferWriter<byte> _buffer = new();

    /// <summary>상한을 넘는 순간 바로 TooLarge를 돌려 더 모으지 않는다. 완성되거나 넘으면 모은 것을 비운다.</summary>
    public PortalAssembly Add(byte[] fragment, bool endOfMessage)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        if ((long)_buffer.WrittenCount + fragment.Length > MaxMessageBytes)
        {
            _buffer.Clear();
            return new PortalAssembly(PortalAssemblyState.TooLarge, null);
        }

        _buffer.Write(fragment);
        if (!endOfMessage)
        {
            return new PortalAssembly(PortalAssemblyState.Incomplete, null);
        }

        var bytes = _buffer.WrittenSpan.ToArray();
        _buffer.Clear();
        return new PortalAssembly(PortalAssemblyState.Complete, bytes);
    }
}
