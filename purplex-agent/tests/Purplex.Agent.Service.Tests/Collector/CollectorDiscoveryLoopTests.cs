using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Collector;

namespace Purplex.Agent.Service.Tests.Collector;

/// <summary>목록 다시 묻기 반복은 한 번의 묻기에서 어떤 예외가 나도 멈추지 않고 다음 주기에 다시 묻는다(COLL-001 BR-84, BR-35).</summary>
public sealed class CollectorDiscoveryLoopTests
{
    private const string Fallback = "http://10.0.80.11:3030";
    private static readonly TimeSpan Period = TimeSpan.FromSeconds(10);

    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly FirstCallThrowsPortal _portal = new();
    private readonly FirstCallThrowsMembers _members = new();

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Theory]
    [Trait("Scenario", "COLL-001/S-73")]
    [InlineData("portal")]
    [InlineData("members")]
    public async Task RunAsync_FirstAskThrows_AsksAgainNextPeriod(string thrower)
    {
        _portal.Throws = thrower == "portal";
        _members.Throws = thrower == "members";
        using var stop = new CancellationTokenSource();
        var run = Loop().RunAsync(stop.Token);

        Assert.True(SpinWait.SpinUntil(() => _portal.Asked == 1, TimeSpan.FromSeconds(10)), "첫 묻기가 없습니다");
        var waiting = SpinWait.SpinUntil(() => _clock.HasTimerDueIn(Period), TimeSpan.FromSeconds(5));
        _clock.Advance(Period);

        Assert.True(waiting, $"예외 뒤에 다음 주기 대기를 걸지 않았습니다 (반복 상태: {run.Status})");
        Assert.True(SpinWait.SpinUntil(() => _portal.Asked == 2, TimeSpan.FromSeconds(10)), "다음 주기에 다시 묻지 않았습니다");
        stop.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }

    // Scenario: COLL-001/S-75 목록 묻기에서 예상하지 못한 예외가 나면 L415를 남기고 다음 주기에 다시 묻는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-75")]
    public async Task RunAsync_PortalAskThrowsUnexpected_LogsL415OnceAndAsksAgain()
    {
        _portal.Throws = true;
        _portal.Message = "boom";
        using var stop = new CancellationTokenSource();

        var run = Loop().RunAsync(stop.Token);
        Assert.True(SpinWait.SpinUntil(() => _portal.Asked == 1, TimeSpan.FromSeconds(10)), "첫 묻기가 없습니다");
        Assert.True(SpinWait.SpinUntil(() => _clock.HasTimerDueIn(Period), TimeSpan.FromSeconds(5)), "다음 주기 대기가 없습니다");
        _clock.Advance(Period);

        Assert.True(SpinWait.SpinUntil(() => _portal.Asked == 2, TimeSpan.FromSeconds(10)), "다음 주기에 다시 묻지 않았습니다");
        Assert.Single(_log.Warnings, w => w == "Collector 목록을 묻다가 예상하지 못한 예외가 났습니다: InvalidOperationException: boom");
        stop.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private CollectorDiscoveryLoop Loop()
    {
        var batch = new CollectorLogBatch(_log);
        var discovery = new CollectorDiscovery(
            new CollectorDiscoverySources(_portal, _members),
            new CollectorDiscoveryOptions(new CollectorFallbacks([Fallback], []), Tls: false),
            new CollectorDiscoveryRuntime(new FoundCollectors(), _clock, batch));
        return new CollectorDiscoveryLoop(discovery, batch, new CollectorDiscoverySchedule(Period, _clock));
    }

    /// <summary>처음 한 번은 (Throws가 참이면) 예상하지 못한 예외를 던지고, 그 뒤로는 실패(노드 0개 아님, 실패)를 돌려주는 포털 목록 묻기.</summary>
    private sealed class FirstCallThrowsPortal : IPortalCollectorSource
    {
        private int _asked;

        public bool Throws { get; set; }

        public string Message { get; set; } = "예상하지 못한 실패";

        public int Asked => Volatile.Read(ref _asked);

        public Task<PortalCollectorAnswer> AskAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _asked) == 1 && Throws)
            {
                throw new InvalidOperationException(Message);
            }

            return Task.FromResult(new PortalCollectorAnswer(false, []));
        }
    }

    /// <summary>처음 한 번은 (Throws가 참이면) 연결 만들기 예외를 그대로 던지고, 그 뒤로는 구성원 하나를 돌려주는 GetClusterMembers.</summary>
    private sealed class FirstCallThrowsMembers : ICollectorMemberSource
    {
        private int _asked;

        public bool Throws { get; set; }

        public Task<CollectorMemberAnswer> AskAsync(string address, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _asked) == 1 && Throws)
            {
                throw new UriFormatException("Invalid URI");
            }

            return Task.FromResult(new CollectorMemberAnswer([new ClusterMemberEntry("c1", "10.0.80.11", 3030)], null));
        }
    }
}
