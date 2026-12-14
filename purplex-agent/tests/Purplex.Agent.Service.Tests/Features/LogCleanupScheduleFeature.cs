using Purplex.Agent.Infrastructure.LogRetention;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 로그 정리 회차의 시각(LOG-001 BR-30). 가짜 시계를 2시간 넘게 옮겨 오래 걸리므로
/// <see cref="LogCleanupFeature"/>와 동시에 돌도록 클래스를 나눈다.
/// </summary>
public sealed class LogCleanupScheduleFeature
{
    // Scenario: LOG-001/S-30 첫 회차는 시작 60초 뒤, 다음 회차는 앞 회차가 끝난 때부터 3,600초 뒤이다
    [Fact]
    [Trait("Scenario", "LOG-001/S-30")]
    public async Task Start_RoundTakingFiveSeconds_RunsAtSixtyThenAfterEachEnd()
    {
        // Given
        using var store = new WrappedLogFileStore(new LogFileStore()) { SentListDelay = TimeSpan.FromSeconds(5) };
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        store.Clock = rig.Clock;
        var start = rig.Clock.GetUtcNow();
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(7300);
        // Then
        Assert.True(LogCleanupRig.WaitUntil(() => store.SentListSpans.Count >= 3));
        var spans = store.SentListSpans;
        Assert.Equal([60, 3665, 7270], spans.Select(span => (int)(span.Start - start).TotalSeconds).Take(3));
        Assert.True(spans[0].End <= spans[1].Start && spans[1].End <= spans[2].Start);
    }
}
