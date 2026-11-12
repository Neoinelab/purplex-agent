using System.Net;
using System.Security.AccessControl;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>Core의 Windows 조건을 FWPM_FILTER_CONDITION0으로 옮긴다(RPC-005 4.3절). 큰 값은 <see cref="NativeScope"/> 메모리에 둔다.</summary>
internal static class ConditionEncoder
{
    public static ConditionRecord Encode(WindowsCondition condition, NativeScope scope) => condition.Field switch
    {
        WindowsConditionField.InterfaceUuid => Pointer(FilterNativeValues.ConditionRpcIfUuid, FilterNativeValues.TypeByteArray16, scope.StoreBytes(Guid.Parse(condition.Value).ToByteArray())),
        WindowsConditionField.Opnum => Inline(FilterNativeValues.ConditionRpcOpnum, FilterNativeValues.TypeUint16, ushort.Parse(condition.Value, System.Globalization.CultureInfo.InvariantCulture)),
        WindowsConditionField.RemoteAddressV4 => EncodeV4(condition, scope),
        WindowsConditionField.RemoteAddressV6 => EncodeV6(condition, scope),
        WindowsConditionField.RpcProtocol => EncodeProtocol(condition),
        WindowsConditionField.RemoteUserToken => EncodeDescriptor(condition, scope),
        _ => throw new ArgumentOutOfRangeException(nameof(condition), "알 수 없는 조건 종류입니다"),
    };

    private static ConditionRecord EncodeV4(WindowsCondition condition, NativeScope scope)
    {
        var field = FilterNativeValues.ConditionRemoteAddressV4;
        if (condition.Comparison != WindowsComparison.InRange)
        {
            return Inline(field, FilterNativeValues.TypeUint32, HostOrder(IPAddress.Parse(condition.Value)));
        }

        var parts = condition.Value.Split('/');
        var pair = scope.Store(new AddressMaskV4 { Address = HostOrder(IPAddress.Parse(parts[0])), Mask = HostOrder(IPAddress.Parse(parts[1])) });
        return Pointer(field, FilterNativeValues.TypeV4AddrMask, pair);
    }

    private static ConditionRecord EncodeV6(WindowsCondition condition, NativeScope scope)
    {
        var field = FilterNativeValues.ConditionRemoteAddressV6;
        if (condition.Comparison != WindowsComparison.InRange)
        {
            return Pointer(field, FilterNativeValues.TypeByteArray16, scope.StoreBytes(IPAddress.Parse(condition.Value).GetAddressBytes()));
        }

        var parts = condition.Value.Split('/');
        var bytes = new byte[17];
        IPAddress.Parse(parts[0]).GetAddressBytes().CopyTo(bytes, 0);
        bytes[16] = byte.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
        return Pointer(field, FilterNativeValues.TypeV6AddrMask, scope.StoreBytes(bytes));
    }

    private static ConditionRecord EncodeProtocol(WindowsCondition condition)
    {
        byte protocol = condition.Value switch
        {
            "Tcp" => FilterNativeValues.ProtocolTcp,
            "NamedPipe" => FilterNativeValues.ProtocolNamedPipe,
            "Http" => FilterNativeValues.ProtocolHttp,
            _ => FilterNativeValues.ProtocolLocalRpc,
        };
        var record = Inline(FilterNativeValues.ConditionRpcProtocol, FilterNativeValues.TypeUint8, protocol);
        record.MatchType = condition.Comparison == WindowsComparison.NotEqual ? FilterNativeValues.MatchNotEqual : FilterNativeValues.MatchEqual;
        return record;
    }

    private static ConditionRecord EncodeDescriptor(WindowsCondition condition, NativeScope scope)
    {
        var descriptor = new RawSecurityDescriptor(condition.Value);
        var binary = new byte[descriptor.BinaryLength];
        descriptor.GetBinaryForm(binary, 0);
        var blob = scope.Store(new ByteBlobRecord { Size = (uint)binary.Length, Data = scope.StoreBytes(binary) });
        return Pointer(FilterNativeValues.ConditionRemoteUserToken, FilterNativeValues.TypeSecurityDescriptor, blob);
    }

    private static ConditionRecord Inline(Guid field, uint type, ulong value) =>
        new() { FieldKey = field, MatchType = FilterNativeValues.MatchEqual, Value = new ValueRecord { Type = type, Raw = value } };

    private static ConditionRecord Pointer(Guid field, uint type, nint address) =>
        Inline(field, type, (ulong)address);

    /// <summary>Windows는 IPv4 주소를 호스트 바이트 순서 32비트 정수로 받는다.</summary>
    internal static uint HostOrder(IPAddress address)
    {
        var octets = address.GetAddressBytes();
        return ((uint)octets[0] << 24) | ((uint)octets[1] << 16) | ((uint)octets[2] << 8) | octets[3];
    }
}
