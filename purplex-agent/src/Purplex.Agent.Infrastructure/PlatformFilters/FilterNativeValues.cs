namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>Windows SDK(fwpmu.h·fwptypes.h)가 정한 GUID와 상수. 값은 헤더 그대로다.</summary>
internal static class FilterNativeValues
{
    public const uint AuthnDefault = 0xFFFFFFFF;
    public const uint SessionFlagDynamic = 1;
    public const uint PersistentFlag = 1;
    public const uint TransactionWaitMilliseconds = 10_000;

    public const uint TypeUint8 = 1;
    public const uint TypeUint16 = 2;
    public const uint TypeUint32 = 3;
    public const uint TypeUint64 = 4;
    public const uint TypeByteArray16 = 11;
    public const uint TypeSecurityDescriptor = 14;
    public const uint TypeV4AddrMask = 0x100;
    public const uint TypeV6AddrMask = 0x101;

    public const uint MatchEqual = 0;
    public const uint MatchNotEqual = 10;

    public const uint ActionBlock = 0x1001;
    public const uint ActionPermit = 0x1002;

    public const byte ProtocolTcp = 1;
    public const byte ProtocolNamedPipe = 2;
    public const byte ProtocolLocalRpc = 3;
    public const byte ProtocolHttp = 4;

    public const uint ErrorAccessDenied = 5;
    public const uint ErrorAccessDeniedHresult = 0x80070005;
    public const uint ConditionNotFound = 0x80320002;
    public const uint ProviderNotFound = 0x80320005;
    public const uint SublayerNotFound = 0x80320007;

    public static readonly Guid LayerRpcUm = new(0x75a89dda, 0x95e4, 0x40f3, 0xad, 0xc7, 0x76, 0x88, 0xa9, 0xc8, 0x47, 0xe1);
    public static readonly Guid SublayerRpcAudit = new(0x758c84f4, 0xfb48, 0x4de9, 0x9a, 0xeb, 0x3e, 0xd9, 0x55, 0x1a, 0xb1, 0xfd);
    public static readonly Guid ConditionRpcIfUuid = new(0x7c9c7d9f, 0x0075, 0x4d35, 0xa0, 0xd1, 0x83, 0x11, 0xc4, 0xcf, 0x6a, 0xf1);
    public static readonly Guid ConditionRpcOpnum = new(0xd58efb76, 0xaab7, 0x4148, 0xa8, 0x7e, 0x95, 0x81, 0x13, 0x41, 0x29, 0xb9);
    public static readonly Guid ConditionRpcProtocol = new(0x2717bc74, 0x3a35, 0x4ce7, 0xb7, 0xef, 0xc8, 0x38, 0xfa, 0xbd, 0xec, 0x45);
    public static readonly Guid ConditionRemoteUserToken = new(0x9bf0ee66, 0x06c9, 0x41b9, 0x84, 0xda, 0x28, 0x8c, 0xb4, 0x3a, 0xf5, 0x1f);
    public static readonly Guid ConditionRemoteAddressV4 = new(0x1febb610, 0x3bcc, 0x45e1, 0xbc, 0x36, 0x2e, 0x06, 0x7e, 0x2c, 0xb1, 0x86);
    public static readonly Guid ConditionRemoteAddressV6 = new(0x246e1d8c, 0x8bee, 0x4018, 0x9b, 0x98, 0x31, 0xd4, 0x58, 0x2f, 0x33, 0x61);
}
