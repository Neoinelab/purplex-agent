namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>운영 GUID와 표시 이름(RPC-005 4.2절). 한 번 출시하면 바꾸지 않는다.</summary>
public static class PlatformFilterIds
{
    public const string ProviderName = "Purplex Agent";

    public const string SublayerName = "Purplex RPC platform rules";

    public const string ProbeFilterName = "Purplex RPC opnum probe";

    public const ulong SublayerWeight = 0x8000;

    public static Guid ProviderKey { get; } = new("0b9d6a3e-5c1f-4e72-9a48-3f6d2c8e1b57");

    public static Guid SublayerKey { get; } = new("d27a41c8-86e3-4b0f-a5d9-71c3e4f80a26");

    public static Guid ProbeInterfaceUuid { get; } = new("6e53f1a9-2d84-4c7b-8b16-e09a35d7c4f2");
}

/// <summary>한 엔진이 쓰는 공급자·하위 계층 GUID. 운영은 <see cref="PlatformFilterIds"/> 값이고 시험은 새로 만든 값을 쓴다.</summary>
public sealed record PlatformFilterIdentity(Guid ProviderKey, Guid SublayerKey);
