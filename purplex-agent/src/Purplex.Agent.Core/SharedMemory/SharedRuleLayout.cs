namespace Purplex.Agent.Core.SharedMemory;

/// <summary>규칙 공유 메모리의 바이트 배치(LDAP-001 4.1절). 네이티브 shared_rule_header와 같은 표를 쓴다.</summary>
public static class SharedRuleLayout
{
    public const int HeaderSize = 128;
    public const int SlotCapacity = 1048576;
    public const int SlotCount = 2;
    public const int TotalSize = HeaderSize + (SlotCount * SlotCapacity);
    public const int SlotInfoSize = 32;
    public const int SequenceOffset = 16;
    public const uint FormatVersion = 1;

    private const int FirstSlotInfoOffset = 32;

    public static int DocumentOffset(int slot) => HeaderSize + (slot * SlotCapacity);

    public static int SlotInfoOffset(int slot) => FirstSlotInfoOffset + (slot * SlotInfoSize);
}
