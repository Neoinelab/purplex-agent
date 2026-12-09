using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Startup;

/// <summary>LDAP 주입 경로와 RPC 시작 경로가 함께 쓰는 시계, 로그, 상태 사유 모음.</summary>
public sealed record PathServices(TimeProvider Clock, IAgentLog Log, StatusReasons Reasons)
{
    /// <summary>LSASS 주입 상황을 적는 곳. 없으면 적지 않는다(PORTAL-004 BR-27).</summary>
    public LsassInjectionJournal? Journal { get; init; }

    /// <summary>주입 자리의 사유를 켠다. 문구 앞머리는 여기서 붙인다(4.3절).</summary>
    public void SetInjectionReason(string cause) =>
        Reasons.Set(StatusReasonSlot.Injection, InjectionReasons.Prefix + cause);
}
