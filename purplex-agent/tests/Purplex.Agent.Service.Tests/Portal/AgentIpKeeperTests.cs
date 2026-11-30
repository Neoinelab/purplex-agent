using Purplex.Agent.Core.Portal;
using Purplex.Agent.Service.Portal;

namespace Purplex.Agent.Service.Tests.Portal;

/// <summary>포털 세션이 새로 구한 agent_ip를 늦게 끝난 처음 조회가 덮지 않는다(COLL-001 BR-29).</summary>
public sealed class AgentIpKeeperTests
{
    // Scenario: COLL-001/S-76 처음 값을 구하는 동안 포털 세션이 새 값을 구하면 새 값이 남는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-76")]
    public async Task Latest_FirstLookupFinishesAfterRefresh_KeepsRefreshedValue()
    {
        using var source = new FirstCallBlocksSource();
        var keeper = new AgentIpKeeper(Options(), source);

        var first = Task.Run(() => keeper.Latest);
        Assert.True(source.FirstStarted.Wait(TimeSpan.FromSeconds(10)), "처음 조회가 시작되지 않았습니다");
        var refreshed = keeper.Refresh();
        source.ReleaseFirst.Set();
        await first.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("10.0.1.20", refreshed);
        Assert.Equal("10.0.1.20", keeper.Latest);
    }

    private static PortalOptions Options() => new()
    {
        AgentId = "agent-1",
        Url = "wss://portal.corp.example/ws",
        BaseUrl = "https://portal.corp.example",
        UsesTls = true,
        TlsSetting = true,
        InsecureSkipVerify = false,
        HeartbeatInterval = TimeSpan.FromSeconds(30),
    };

    /// <summary>첫 호출은 풀릴 때까지 멈췄다가 "0.0.0.0"을, 그 뒤 호출은 곧바로 "10.0.1.20"을 돌려준다.</summary>
    private sealed class FirstCallBlocksSource : IAgentIpSource, IDisposable
    {
        private int _calls;

        public ManualResetEventSlim FirstStarted { get; } = new();

        public ManualResetEventSlim ReleaseFirst { get; } = new();

        public string Local(string portalHost)
        {
            if (Interlocked.Increment(ref _calls) != 1)
            {
                return "10.0.1.20";
            }

            FirstStarted.Set();
            ReleaseFirst.Wait(TimeSpan.FromSeconds(10));
            return "0.0.0.0";
        }

        public void Dispose()
        {
            FirstStarted.Dispose();
            ReleaseFirst.Dispose();
        }
    }
}
