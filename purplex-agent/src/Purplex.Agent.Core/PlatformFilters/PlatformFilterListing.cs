using System.Globalization;
using System.Net;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>Windows에서 읽은 우리 필터를 <c>filters</c> 명령의 출력 줄로 바꾼다(BR-44, 4.5절). Windows 조건을 거꾸로 읽어 규칙 표기로 적는다.</summary>
public static class PlatformFilterListing
{
    private const string UnknownText = "unknown";

    public static IReadOnlyList<string> Lines(EngineSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var lines = new List<string>
        {
            $"filters: provider={YesNo(snapshot.ProviderExists)} sublayer={YesNo(snapshot.SublayerExists)} decision={snapshot.Decisions.Count} audit={snapshot.Audits.Count}",
        };
        lines.AddRange(snapshot.Decisions.Select(filter => Line(filter, filter.Action == PlatformFilterAction.Permit ? "allow" : "block")));
        lines.AddRange(snapshot.Audits.Select(filter => Line(filter, "audit")));
        return lines;
    }

    public static string YesNo(bool value) => value ? "yes" : "no";

    private static string Line(EngineFilter filter, string kind) =>
        $"{kind} {filter.Weight} {ConditionText(filter.Conditions)} | {NameOf(filter.DisplayName)}";

    private static string NameOf(string displayName)
    {
        if (displayName.StartsWith(PlatformFilterNames.DecisionPrefix, StringComparison.Ordinal))
        {
            return displayName[PlatformFilterNames.DecisionPrefix.Length..];
        }

        return displayName.StartsWith(PlatformFilterNames.AuditPrefix, StringComparison.Ordinal) ? displayName[PlatformFilterNames.AuditPrefix.Length..] : displayName;
    }

    private static string ConditionText(IReadOnlyList<WindowsCondition> conditions) =>
        string.Join(' ', conditions.Select(Describe).OrderBy(item => item.Rank).Select(item => item.Text));

    private static (int Rank, string Text) Describe(WindowsCondition condition) => condition.Field switch
    {
        WindowsConditionField.InterfaceUuid => Equal(0, "uuid", condition),
        WindowsConditionField.Opnum => Equal(1, "opnum", condition),
        WindowsConditionField.RemoteAddressV4 => (2, Wrap("ip", Ipv4(condition))),
        WindowsConditionField.RemoteAddressV6 => (2, Wrap("ip", Ipv6(condition))),
        WindowsConditionField.RpcProtocol => (3, Wrap("protocol", Protocol(condition))),
        WindowsConditionField.RemoteUserToken => (4, Wrap("sid", Sid(condition))),
        _ => (5, UnknownText),
    };

    private static (int Rank, string Text) Equal(int rank, string name, WindowsCondition condition) =>
        (rank, Wrap(name, condition.Comparison == WindowsComparison.Equal ? condition.Value : null));

    private static string Wrap(string name, string? value) => value is null ? UnknownText : name + "=" + value;

    private static string? Ipv4(WindowsCondition condition)
    {
        if (condition.Comparison == WindowsComparison.Equal)
        {
            return condition.Value;
        }

        var parts = condition.Value.Split('/');
        return condition.Comparison == WindowsComparison.InRange && parts.Length == 2 && IPAddress.TryParse(parts[1], out var mask)
            ? parts[0] + "/" + PrefixOf(mask)
            : null;
    }

    private static string? Ipv6(WindowsCondition condition) =>
        condition.Comparison is WindowsComparison.Equal or WindowsComparison.InRange ? condition.Value : null;

    private static string PrefixOf(IPAddress mask) =>
        mask.GetAddressBytes().Sum(octet => int.PopCount(octet)).ToString(CultureInfo.InvariantCulture);

    private static string? Protocol(WindowsCondition condition) => (condition.Comparison, condition.Value) switch
    {
        (WindowsComparison.Equal, "Tcp") => "ncacn_ip_tcp",
        (WindowsComparison.Equal, "NamedPipe") => "ncacn_np",
        (WindowsComparison.Equal, "Http") => "ncacn_http",
        (WindowsComparison.Equal, "LocalRpc") => "ncalrpc",
        (WindowsComparison.NotEqual, "LocalRpc") => "remote",
        _ => null,
    };

    private static string? Sid(WindowsCondition condition) =>
        condition.Comparison == WindowsComparison.GrantsAccess && SidDescriptor.SidsOf(condition.Value) is { } sids
            ? string.Join(',', sids)
            : null;
}
