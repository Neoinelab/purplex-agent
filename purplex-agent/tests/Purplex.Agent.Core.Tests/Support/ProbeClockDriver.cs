using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// Fake 시계를 옮기고, 조사 작업이 한 번 돌아 결과를 캐시에 넣고 다음 기다림을 걸 때까지 실제 시간으로 짧게 기다린다(조사에 걸리는 시간이 아니라 스레드 전환 대기).
/// Service.Tests도 링크해서 쓴다.
/// </summary>
internal sealed class ProbeClockDriver
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    private readonly ManualTimeProvider _clock;
    private readonly FakeProcessInfoPort _port;
    private readonly InjectionProbeCache _cache;

    public ProbeClockDriver(ManualTimeProvider clock, FakeProcessInfoPort port, InjectionProbeCache cache)
    {
        _clock = clock;
        _port = port;
        _cache = cache;
    }

    /// <summary>시계를 옮기고 조사가 한 번 끝나 다음 기다림이 걸릴 때까지 기다린다.</summary>
    public void Tick(int seconds)
    {
        var completedBefore = _port.CompletedLists;
        var cacheBefore = _cache.Latest;
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        Assert.True(SpinWait.SpinUntil(() => _port.CompletedLists > completedBefore, WaitLimit), "조사가 돌지 않았습니다");
        Assert.True(SpinWait.SpinUntil(() => !ReferenceEquals(_cache.Latest, cacheBefore), WaitLimit), "조사 결과가 캐시에 들어가지 않았습니다");
        Assert.True(SpinWait.SpinUntil(() => _clock.ActiveTimerCount > 0, WaitLimit), "다음 기다림이 걸리지 않았습니다");
    }

    /// <summary>조사 작업이 첫 기다림을 걸 때까지 기다린다. 시계를 옮기기 전에 불러야 기다림이 옮긴 시간보다 먼저 걸린다.</summary>
    public void WaitUntilArmed() =>
        Assert.True(SpinWait.SpinUntil(() => _clock.ActiveTimerCount > 0, WaitLimit), "조사 작업이 기다림을 걸지 않았습니다");

    /// <summary>조사가 돌지 않아야 하는 시간만큼 시계를 옮긴다.</summary>
    public void Pass(int seconds) => _clock.Advance(TimeSpan.FromSeconds(seconds));
}
