using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Service.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 서비스 모드에서만 포털에 연결하고 포털이 보호를 막지 않게 한다(PORTAL-001 BR-60~BR-63).</summary>
public sealed class PortalStartupFeature
{
    private const string NotSystem =
        "DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다; RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다";

    private static async Task<PortalFakeSet> RunCommandAsync(string command)
    {
        using var harness = AgentHarness.WithEmptyApplicationFolder();
        var fakes = new PortalFakeSet(TimeProvider.System, new CallOrder(), PortalTokenFileRead.Decrypted("tok-9f3a-SECRET"));
        Action<IServiceCollection> overrides = services =>
        {
            fakes.Register(services);
            services.AddSingleton<Purplex.Agent.Core.Probing.IProcessInfoPort>(new FakeProcessInfoPort(TimeProvider.System));
            services.AddSingleton<IPlatformFilterEngine>(new FakePlatformFilterEngine());
        };
        string[] arguments = command == "validate" ? ["validate", harness.Workspace.PathOf("missing.json")] : [command];
        await harness.RunWithServicesAsync(overrides, arguments);
        return fakes;
    }

    // Scenario: PORTAL-001/S-64 서비스 모드가 아니면 포털에 연결하지 않고 토큰도 읽지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-64")]
    [InlineData("console")]
    [InlineData("validate")]
    [InlineData("injection")]
    [InlineData("filters")]
    public async Task Run_NotServiceMode_NeverConnectsOrReadsToken(string form)
    {
        // Given
        using var rig = new PortalRig(new PortalRigOptions { IsService = false });
        var fakes = new PortalFakeSet(TimeProvider.System, new CallOrder(), PortalTokenFileRead.Decrypted("tok-9f3a-SECRET"));
        // When
        if (form == "console")
        {
            await rig.StartAsync();
            Thread.Sleep(300);
        }
        else
        {
            fakes = await RunCommandAsync(form);
        }

        // Then
        var portal = form == "console" ? rig.Portal : fakes.Portal;
        var reads = form == "console" ? rig.Token.Reads : fakes.Token.Reads;
        var log = form == "console" ? rig.Log : fakes.Log;
        Assert.Empty(portal.Handshakes);
        Assert.Equal(0, reads);
        Assert.DoesNotContain(log.Lines, line => line.Message.StartsWith("포털", StringComparison.Ordinal));
    }

    // Scenario: PORTAL-001/S-65 두 안전 잠금이 모두 거절해도 서비스 모드면 포털에 연결해 fail을 알린다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-65")]
    public async Task Run_BothSafetyGatesRefuse_StillConnectsAndReportsFail()
    {
        // Given
        using var rig = new PortalRig(new PortalRigOptions { Account = "DOMAIN\\operator" });
        // When
        await rig.StartConnectedAsync();
        rig.AdvanceSeconds(30);
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Connections[0].MessageTypes().Contains("heartbeat")));
        var connection = rig.Portal.Connections[0];
        Assert.Equal(["register", "heartbeat"], connection.MessageTypes().Take(2));
        var heartbeat = connection.Sent[1];
        Assert.Equal("fail", PortalProbe.PayloadText(heartbeat, "status"));
        Assert.Equal(NotSystem, PortalProbe.PayloadText(heartbeat, "message"));
        foreach (var field in new[] { "eventsPerSecond", "eventsPerMinute", "eventsPerHour", "acceptedPerDay", "failedCount", "pendingQueueCount" })
        {
            Assert.Equal("0", PortalProbe.PayloadText(heartbeat, field));
        }
    }

    // Scenario: PORTAL-001/S-66 포털이 응답하지 않아도 서비스 시작과 보호 시작 경로는 기다리지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-66")]
    public async Task Start_PortalNeverAnswers_DoesNotWaitAndReadsTokenBeforeHandshake()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Fallback = PortalPlan.Hang();
        // When
        await rig.StartAsync().WaitAsync(TimeSpan.FromSeconds(5));
        // Then
        Assert.True(rig.Host.WaitForPaths());
        Assert.True(rig.WaitForHandshakes(1));
        var calls = rig.Order.Calls.ToList();
        Assert.True(calls.IndexOf("토큰 읽기") >= 0 && calls.IndexOf("토큰 읽기") < calls.IndexOf("핸드셰이크"));
        Assert.Equal(1, rig.Order.CountOf("주입 시도"));
    }
}
