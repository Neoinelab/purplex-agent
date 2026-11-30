using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 포털이 꺼져도 에이전트는 보낼 Collector를 찾는다(COLL-001 BR-35, BR-39, BR-41).
/// 대체: 포털 WebSocket·REST(메모리 모의 포털), Collector(메모리 gRPC 호출 가짜), 시계(가짜 시계).
/// </summary>
public sealed class CollectorDiscoveryFeature : IDisposable
{
    private static readonly Dictionary<string, string> EveryTenSeconds = new() { ["ClusterDiscoveryIntervalSec"] = "10" };

    private readonly CollectorRig _rig = new(new CollectorRigOptions { Settings = EveryTenSeconds });

    // Scenario: COLL-001/S-23 목록은 앞 묻기가 끝난 때부터 주기마다 하나씩 다시 묻는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-23")]
    public async Task SlowFirstAnswer_NextAsksAreTimedFromCompletionOneAtATime()
    {
        // Given
        var start = GivenFirstPortalAnswerTakes(TimeSpan.FromMilliseconds(3000));
        // When
        await WhenStartedAndClockRunsTo(start, TimeSpan.FromMilliseconds(3000), TimeSpan.FromMilliseconds(30000));
        // Then
        ThenPortalWasAskedAt(start, 0, 13000, 23000);
        Assert.Equal(1, _rig.PortalWatch.MaxInFlight);
    }

    // Scenario: COLL-001/S-27 같은 결과의 묻기는 로그를 되풀이하지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-27")]
    public async Task SameAnswerRepeated_LogsOnlyFirstAndChangedResults()
    {
        // Given
        GivenPortalAnswers("collectors-mixed.portal.json");
        // When
        await WhenStartedAndListChangesAfter(TimeSpan.FromSeconds(25), "collectors-running.portal.json", TimeSpan.FromSeconds(10));
        // Then
        Assert.Equal(1, _rig.Log.CountOf("WRN", "상태 값이 없는 Collector 노드를 건너뜁니다: 2번째 노드 (id c2)"));
        Assert.Equal(1, _rig.Log.CountOf("INF", "Collector 목록을 받았습니다: 실행 중 1개 (10.0.80.11:3030)"));
        Assert.Equal(1, _rig.Log.CountOf("INF", "Collector 목록을 받았습니다: 실행 중 2개 (10.0.80.11:3030, 10.0.80.12:3030)"));
        Assert.Equal(4, _rig.Rig.Collectors.Requests.Count);
    }

    // Scenario: COLL-001/S-29 목록 묻기가 계속 실패해도 상태는 running이다
    [Fact]
    [Trait("Scenario", "COLL-001/S-29")]
    public async Task ListAlwaysFails_HealthStaysRunningWithoutCollectorReason()
    {
        // Given
        _rig.Rig.Collectors.Plan = CollectorPlan.Status(503);
        await _rig.Rig.StartConnectedAsync();
        // 가짜 LDAP DLL은 보고를 보내지 않으므로, 60초 동안 Collector와 무관한 protection_added 30초 대기 사유가 켜지지 않게 보호 시작 보고를 미리 넣는다.
        _rig.Rig.Get<IProtectionEventSink>().OnProtectionAdded();
        // When
        _rig.Rig.AdvanceSeconds(60);
        var health = _rig.AskHealth();
        // Then
        Assert.True(_rig.Rig.Collectors.Requests.Count >= 2, "목록을 다시 묻지 않았습니다");
        Assert.Equal("running", PortalProbe.PayloadText(health, "status"));
        Assert.DoesNotContain("Collector", PortalProbe.PayloadText(health, "message"), StringComparison.Ordinal);
    }

    public void Dispose() => _rig.Dispose();

    private DateTimeOffset GivenFirstPortalAnswerTakes(TimeSpan delay)
    {
        _rig.Rig.Collectors.Plan = _rig.Rig.Collectors.Plan with { Delay = delay };
        return _rig.Rig.Clock.GetUtcNow();
    }

    private void GivenPortalAnswers(string file) => _rig.Rig.Collectors.Plan = CollectorPlan.Ok(ContractSamples.ReadText($"portal-rest/{file}"));

    /// <summary>
    /// 서비스를 시작하고 가짜 시계를 end까지 옮긴다. 첫 응답이 끝나는 시각(firstAnswer)까지 옮긴 뒤로는 묻기 반복이 대기를 걸 때마다
    /// 그 대기가 깨어날 시각까지만 옮긴다. 묶음 실행에서 스레드 풀이 바쁘면 깨어난 코드가 늦게 돌아 시계가 먼저 지나가 시각이 밀리므로,
    /// 실제 시간이 아니라 관찰한 대기로 진행을 맞춘다. 대기 시각은 제품이 정한 값 그대로이므로 틀린 주기는 Then의 단언이 잡는다.
    /// </summary>
    private async Task WhenStartedAndClockRunsTo(DateTimeOffset start, TimeSpan firstAnswer, TimeSpan end)
    {
        await _rig.Rig.StartAsync();
        Assert.True(PortalRig.WaitUntil(() => _rig.Rig.Collectors.Requests.Count == 1), "첫 목록 묻기가 없습니다");
        _rig.Rig.Collectors.Plan = _rig.Rig.Collectors.Plan with { Delay = TimeSpan.Zero };
        PortalRig.WaitUntil(() => _rig.Rig.Clock.HasTimerDueAt(start + firstAnswer));
        AdvanceTo(start + firstAnswer);
        var clock = _rig.DiscoveryClock ?? throw new InvalidOperationException("목록 묻기 반복의 시계를 감싸지 못했습니다");
        for (var seen = 0; ; seen++)
        {
            if (!PortalRig.WaitUntil(() => clock.WakeUps.Count > seen) || clock.WakeUps[seen] > start + end)
            {
                break;
            }

            AdvanceTo(clock.WakeUps[seen]);
        }

        AdvanceTo(start + end);
    }

    private void AdvanceTo(DateTimeOffset moment) => _rig.Rig.Advance(moment - _rig.Rig.Clock.GetUtcNow());

    private async Task WhenStartedAndListChangesAfter(TimeSpan before, string file, TimeSpan after)
    {
        await _rig.Rig.StartAsync();
        _rig.Rig.Advance(before);
        GivenPortalAnswers(file);
        _rig.Rig.Advance(after);
        Assert.True(PortalRig.WaitUntil(() => _rig.Rig.Collectors.Requests.Count == 4), "네 번째 목록 묻기가 없습니다");
        _rig.Rig.Settle();
    }

    private void ThenPortalWasAskedAt(DateTimeOffset start, params int[] milliseconds) =>
        Assert.Equal(milliseconds, _rig.Rig.Collectors.Requests.Select(request => (int)(request.At - start).TotalMilliseconds));
}
