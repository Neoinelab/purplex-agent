using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Hosting;

/// <summary>
/// 운영 조립에서 producer의 알림(<c>EventStages.Protection</c>, <c>IProtectionEventSink</c>)이 보호 대기 판단과 표시 파일 10분 재기에 모두 닿는다(BR-46, BR-51, BR-65).
/// 이벤트 전송 창구 앞에서 가려내는 방식(<c>ProtectionEventRelay</c>)은 이 시험의 대상이 아니다. 알림은 큐를 거치지 않아야 한다.
/// </summary>
public sealed class ProtectionNoticeWiringTests
{
    private const string TimeoutReason = "DLL not injected into LSASS: protection_added 시간 초과 (30초)";

    private static IProtectionEventSink NoticeOf(ProtectionHostRig rig) =>
        rig.Provider.GetRequiredService<EventStages>().Protection ?? throw new InvalidOperationException("EventStages.Protection이 연결되지 않았습니다");

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public void OnProtectionAdded_AfterTimeoutReason_ClearsReasonAndStartsTenMinuteMarkerClock()
    {
        using var rig = new ProtectionHostRig();
        rig.Marker.SetRaw("{\"schemaVersion\":1,\"consecutiveStarts\":1,\"lastStartAt\":\"2026-11-09T01:02:03.123Z\"}");
        rig.Reasons.Set(StatusReasonSlot.Injection, TimeoutReason);

        NoticeOf(rig).OnProtectionAdded();
        rig.Clock.Advance(TimeSpan.FromMinutes(10));
        rig.Provider.GetRequiredService<CrashMarkerKeeper>().Tick();

        Assert.Null(rig.InjectionReason);
        Assert.Null(rig.Marker.Value);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public void OnProtectionRemoved_Notified_SetsReleasedReasonAndStopsMarkerClock()
    {
        using var rig = new ProtectionHostRig();
        rig.Marker.SetRaw("{\"schemaVersion\":1,\"consecutiveStarts\":1,\"lastStartAt\":\"2026-11-09T01:02:03.123Z\"}");
        var notice = NoticeOf(rig);
        notice.OnProtectionAdded();
        rig.Clock.Advance(TimeSpan.FromMinutes(5));

        notice.OnProtectionRemoved("함수 위치 없음");
        rig.Clock.Advance(TimeSpan.FromMinutes(10));
        rig.Provider.GetRequiredService<CrashMarkerKeeper>().Tick();

        Assert.Equal("DLL not injected into LSASS: DLL이 보호를 해제했습니다 (함수 위치 없음)", rig.InjectionReason);
        Assert.Equal(1, rig.Marker.Value);
    }
}
