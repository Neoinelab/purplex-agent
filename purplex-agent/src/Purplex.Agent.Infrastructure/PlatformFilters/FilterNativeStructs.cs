using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>FWPM_DISPLAY_DATA0.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DisplayDataRecord
{
    public nint Name;
    public nint Description;
}

/// <summary>FWP_BYTE_BLOB.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ByteBlobRecord
{
    public uint Size;
    public nint Data;
}

/// <summary>FWP_VALUE0. 작은 값은 <see cref="Raw"/>에 바로, 큰 값은 포인터를 담는다.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ValueRecord
{
    public uint Type;
    public ulong Raw;
}

/// <summary>FWPM_SESSION0.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SessionRecord
{
    public Guid SessionKey;
    public DisplayDataRecord DisplayData;
    public uint Flags;
    public uint TransactionWaitMilliseconds;
    public uint ProcessId;
    public nint Sid;
    public nint UserName;
    public int KernelMode;
}

/// <summary>FWPM_PROVIDER0.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ProviderRecord
{
    public Guid ProviderKey;
    public DisplayDataRecord DisplayData;
    public uint Flags;
    public ByteBlobRecord ProviderData;
    public nint ServiceName;
}

/// <summary>FWPM_SUBLAYER0.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SublayerRecord
{
    public Guid SublayerKey;
    public DisplayDataRecord DisplayData;
    public uint Flags;
    public nint ProviderKey;
    public ByteBlobRecord ProviderData;
    public ushort Weight;
}

/// <summary>FWPM_FILTER_CONDITION0(x64 크기 40바이트). 값(FWP_CONDITION_VALUE0)이 8바이트 정렬이라 24번에서 시작한다.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ConditionRecord
{
    public Guid FieldKey;
    public uint MatchType;
    public ValueRecord Value;
}

/// <summary>FWPM_FILTER_ENUM_TEMPLATE0. 공급자 키만 채워 Windows가 먼저 거르게 한다.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct EnumTemplateRecord
{
    public nint ProviderKey;
    public Guid LayerKey;
    public uint EnumType;
    public uint Flags;
    public nint ProviderContextTemplate;
    public uint ConditionCount;
    public nint Conditions;
    public uint ActionMask;
    public nint CalloutKey;
}

/// <summary>FWP_V4_ADDR_AND_MASK.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct AddressMaskV4
{
    public uint Address;
    public uint Mask;
}

/// <summary>FWPM_FILTER0(x64 크기 200바이트). 필드 위치는 헤더의 정렬 규칙대로 적었다.</summary>
[StructLayout(LayoutKind.Explicit, Size = 200)]
internal struct FilterRecord
{
    [FieldOffset(0)]
    public Guid FilterKey;

    [FieldOffset(16)]
    public DisplayDataRecord DisplayData;

    [FieldOffset(32)]
    public uint Flags;

    [FieldOffset(40)]
    public nint ProviderKey;

    [FieldOffset(64)]
    public Guid LayerKey;

    [FieldOffset(80)]
    public Guid SublayerKey;

    [FieldOffset(96)]
    public ValueRecord Weight;

    [FieldOffset(112)]
    public uint ConditionCount;

    [FieldOffset(120)]
    public nint Conditions;

    [FieldOffset(128)]
    public uint ActionType;

    [FieldOffset(152)]
    public ulong RawContext;
}
