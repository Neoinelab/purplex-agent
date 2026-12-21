using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// DLL이 보낸 누적 유실·오류 수가 직전보다 늘었는지 본다(LDAP-004 BR-29~31).
/// 값은 DLL이 올라올 때마다 0에서 다시 세므로 protection_added를 받으면 기준을 0으로 되돌린다.
/// </summary>
internal sealed class DllCounterWatch
{
    private (long Dropped, long Events, long Other, long Diagnostics, long Faults) _previous;

    public void Reset() => _previous = default;

    public void Observe(LdapEventEntry entry, IAgentLog? log)
    {
        var current = (entry.ConnectionsDropped, entry.EventsLost, entry.OtherLost, entry.DiagnosticsLost, entry.FaultsCaught);
        var grew = current.ConnectionsDropped > _previous.Dropped
            || current.EventsLost > _previous.Events
            || current.OtherLost > _previous.Other
            || current.DiagnosticsLost > _previous.Diagnostics
            || current.FaultsCaught > _previous.Faults;
        _previous = current;
        if (grew)
        {
            // 요청 내용·사용자·DN은 넣지 않고 숫자만 남긴다. 기록 없는 연결 수는 정상 요청으로도 계속 늘어 로그만 쌓이므로 세지 않는다.
            log?.Warning(
                $"LDAP DLL의 유실·오류 수가 늘었습니다 (연결 기록 {current.ConnectionsDropped}, 이벤트 {current.EventsLost}, "
                + $"그 밖 {current.OtherLost}, 진단 {current.DiagnosticsLost}, 잡은 오류 {current.FaultsCaught})");
        }
    }
}
