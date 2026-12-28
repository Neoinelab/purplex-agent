using System.Globalization;
using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>Windows에서 읽은 조건을 Core의 Windows 조건으로 거꾸로 옮긴다. 우리가 만들지 않는 모양이면 알 수 없는 조건으로 돌려 출력이 <c>unknown</c>을 적게 한다.</summary>
internal static unsafe class ConditionDecoder
{
    private const WindowsConditionField UnknownField = (WindowsConditionField)(-1);

    private static readonly WindowsCondition Unknown = new(UnknownField, WindowsComparison.Equal, string.Empty);

    /// <summary>해석하지 못하는 조건은 예외 없이 알 수 없는 조건으로 돌려준다(BR-44).</summary>
    public static WindowsCondition Decode(ConditionRecord record)
    {
        try
        {
            return IsPointerType(record.Value.Type) && record.Value.Raw == 0 ? Unknown : DecodeKnown(record);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            return Unknown;
        }
    }

    private static bool IsPointerType(uint type) =>
        type is FilterNativeValues.TypeByteArray16 or FilterNativeValues.TypeSecurityDescriptor
            or FilterNativeValues.TypeV4AddrMask or FilterNativeValues.TypeV6AddrMask or FilterNativeValues.TypeUint64;

    private static WindowsCondition DecodeKnown(ConditionRecord record)
    {
        var equal = record.MatchType == FilterNativeValues.MatchEqual;
        var notEqual = record.MatchType == FilterNativeValues.MatchNotEqual;
        if (!equal && !notEqual)
        {
            return Unknown;
        }

        var field = record.FieldKey;
        if (field == FilterNativeValues.ConditionRpcProtocol)
        {
            return DecodeProtocol(record, notEqual);
        }

        return !equal ? Unknown : DecodeEqual(record);
    }

    private static WindowsCondition DecodeEqual(ConditionRecord record)
    {
        var field = record.FieldKey;
        var type = record.Value.Type;
        var pointer = (byte*)record.Value.Raw;
        if (field == FilterNativeValues.ConditionRpcIfUuid && type == FilterNativeValues.TypeByteArray16)
        {
            return Of(WindowsConditionField.InterfaceUuid, new Guid(new ReadOnlySpan<byte>(pointer, 16)).ToString("D"));
        }

        if (field == FilterNativeValues.ConditionRpcOpnum && type == FilterNativeValues.TypeUint16)
        {
            return Of(WindowsConditionField.Opnum, ((ushort)record.Value.Raw).ToString(CultureInfo.InvariantCulture));
        }

        return field == FilterNativeValues.ConditionRemoteUserToken ? DecodeDescriptor(record) : DecodeAddress(record);
    }

    private static WindowsCondition DecodeAddress(ConditionRecord record)
    {
        var field = record.FieldKey;
        var type = record.Value.Type;
        var pointer = (byte*)record.Value.Raw;
        if (field == FilterNativeValues.ConditionRemoteAddressV4)
        {
            return type switch
            {
                FilterNativeValues.TypeUint32 => Of(WindowsConditionField.RemoteAddressV4, V4Text((uint)record.Value.Raw)),
                FilterNativeValues.TypeV4AddrMask => Range(WindowsConditionField.RemoteAddressV4, V4Text(*(uint*)pointer) + "/" + V4Text(*(uint*)(pointer + 4))),
                _ => Unknown,
            };
        }

        if (field != FilterNativeValues.ConditionRemoteAddressV6)
        {
            return Unknown;
        }

        return type switch
        {
            FilterNativeValues.TypeByteArray16 => Of(WindowsConditionField.RemoteAddressV6, new IPAddress(new ReadOnlySpan<byte>(pointer, 16)).ToString()),
            FilterNativeValues.TypeV6AddrMask => Range(
                WindowsConditionField.RemoteAddressV6,
                new IPAddress(new ReadOnlySpan<byte>(pointer, 16)).ToString() + "/" + pointer[16].ToString(CultureInfo.InvariantCulture)),
            _ => Unknown,
        };
    }

    private static WindowsCondition DecodeProtocol(ConditionRecord record, bool notEqual)
    {
        if (record.Value.Type != FilterNativeValues.TypeUint8)
        {
            return Unknown;
        }

        var name = (byte)record.Value.Raw switch
        {
            FilterNativeValues.ProtocolTcp => "Tcp",
            FilterNativeValues.ProtocolNamedPipe => "NamedPipe",
            FilterNativeValues.ProtocolHttp => "Http",
            FilterNativeValues.ProtocolLocalRpc => "LocalRpc",
            _ => null,
        };
        return name is null
            ? Unknown
            : new WindowsCondition(WindowsConditionField.RpcProtocol, notEqual ? WindowsComparison.NotEqual : WindowsComparison.Equal, name);
    }

    private static WindowsCondition DecodeDescriptor(ConditionRecord record)
    {
        if (record.Value.Type != FilterNativeValues.TypeSecurityDescriptor)
        {
            return Unknown;
        }

        var blob = *(ByteBlobRecord*)record.Value.Raw;
        var binary = new ReadOnlySpan<byte>((void*)blob.Data, (int)blob.Size).ToArray();
        var sids = AllowedSids(new RawSecurityDescriptor(binary, 0));
        return sids is null
            ? Unknown
            : new WindowsCondition(WindowsConditionField.RemoteUserToken, WindowsComparison.GrantsAccess, SidDescriptor.Make(sids));
    }

    /// <summary>
    /// 우리가 만든 모양(소유자·그룹 SYSTEM, ACE 하나 이상, 모두 허용·권한 0x1·플래그 없음)이면 SID를 <c>S-1-…</c> 표준형으로 ACE 순서대로 돌려준다.
    /// SDDL 글자로 바꾸면 잘 알려진 SID가 별칭(BA 등)이 되므로 쓰지 않는다. 중복 SID는 <see cref="SidDescriptor.SidsOf"/>가 거른다.
    /// </summary>
    private static string[]? AllowedSids(RawSecurityDescriptor descriptor)
    {
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        if (descriptor.Owner != system || descriptor.Group != system || descriptor.DiscretionaryAcl is not { Count: > 0 } acl)
        {
            return null;
        }

        var sids = new string[acl.Count];
        for (var index = 0; index < sids.Length; index++)
        {
            if (acl[index] is not CommonAce { AceType: AceType.AccessAllowed, AccessMask: 1, AceFlags: AceFlags.None } ace)
            {
                return null;
            }

            sids[index] = ace.SecurityIdentifier.Value;
        }

        return sids;
    }

    private static string V4Text(uint hostOrder) =>
        new IPAddress([(byte)(hostOrder >> 24), (byte)(hostOrder >> 16), (byte)(hostOrder >> 8), (byte)hostOrder]).ToString();

    private static WindowsCondition Of(WindowsConditionField field, string value) => new(field, WindowsComparison.Equal, value);

    private static WindowsCondition Range(WindowsConditionField field, string value) => new(field, WindowsComparison.InRange, value);
}
