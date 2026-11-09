using System.Buffers.Binary;

namespace Purplex.Agent.Core.SharedMemory;

/// <summary>머리말 확인과 최초 초기화. 처음 만든 메모리(모두 0)와 다른 형식을 구분해, 남의 형식 위에 쓰지 않으려는 것이다.</summary>
internal static class SharedRuleHeader
{
    private static ReadOnlySpan<byte> Magic => "PXRULMEM"u8;

    private const int VersionOffset = 8;
    private const int SlotSizeOffset = 12;
    private const int IdentityLength = 16;

    /// <summary>쓸 수 있으면 null, 형식이 다르면 오류 문구.</summary>
    public static string? Prepare(ISharedRuleWindow window)
    {
        Span<byte> header = stackalloc byte[SharedRuleLayout.HeaderSize];
        window.Read(0, header);
        if (!header.ContainsAnyExcept((byte)0))
        {
            Initialize(window);
            return null;
        }

        var matches = header[..Magic.Length].SequenceEqual(Magic)
            && BinaryPrimitives.ReadUInt32LittleEndian(header[VersionOffset..]) == SharedRuleLayout.FormatVersion
            && BinaryPrimitives.ReadUInt32LittleEndian(header[SlotSizeOffset..]) == SharedRuleLayout.SlotCapacity;
        return matches ? null : $"공유 메모리 형식이 다릅니다 ({window.Name})";
    }

    private static void Initialize(ISharedRuleWindow window)
    {
        Span<byte> identity = stackalloc byte[IdentityLength];
        Magic.CopyTo(identity);
        BinaryPrimitives.WriteUInt32LittleEndian(identity[VersionOffset..], SharedRuleLayout.FormatVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(identity[SlotSizeOffset..], SharedRuleLayout.SlotCapacity);
        window.Write(0, identity);
    }
}
