using System.Globalization;

namespace Purplex.Agent.Core.Collector;

/// <summary>RPC 인증 번호 → 기존 Collector가 받던 이름(COLL-001 BR-28, Q10). DLL이 값을 얻지 못하면 -1을 보낸다.</summary>
internal static class RpcAuthenticationNames
{
    private const string Unknown = "UNKNOWN";

    public static string Level(long level) => level switch
    {
        1 => "NONE",
        2 => "CONNECT",
        3 => "CALL",
        4 => "PKT",
        5 => "PKT_INTEGRITY",
        6 => "PKT_PRIVACY",
        _ => Unknown,
    };

    /// <summary>표에 없는 0 이상 번호는 정보를 잃지 않게 10진수 글자로 보낸다.</summary>
    public static string Service(long service) => service switch
    {
        0 => "NONE",
        9 => "NEGOTIATE",
        10 => "WINNT",
        14 => "GSS_SCHANNEL",
        16 => "KERBEROS",
        < 0 => Unknown,
        _ => service.ToString(CultureInfo.InvariantCulture),
    };
}
