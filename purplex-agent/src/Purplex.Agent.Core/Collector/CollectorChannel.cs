namespace Purplex.Agent.Core.Collector;

/// <summary>이벤트 종류별 전송 길(COLL-001 2장 "채널"). LDAP과 RPC는 대상·순번·실패 수를 따로 가진다.</summary>
public enum CollectorChannel
{
    Ldap,
    Rpc,
}

/// <summary>로그와 상태 사유에 들어가는 채널 글자(4.7절 <c>&lt;채널&gt;</c>).</summary>
public static class CollectorChannelName
{
    public static string Of(CollectorChannel channel) => channel == CollectorChannel.Ldap ? "LDAP gRPC" : "RPC gRPC";
}
