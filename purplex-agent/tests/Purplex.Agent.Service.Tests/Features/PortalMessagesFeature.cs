using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 포털과 정해진 봉투와 14개 메시지 종류로만 이야기한다(PORTAL-001 BR-31~BR-40).</summary>
public sealed class PortalMessagesFeature
{
    private static readonly string[] AllowedTypes = ["register", "heartbeat", "health"];

    private static PortalRigOptions DebugLogging() =>
        new() { Settings = new Dictionary<string, string> { ["LogLevel"] = "Debug" } };

    private static IReadOnlyList<string> Sent(PortalRig rig) => rig.Portal.Connections[0].Sent;

    // Scenario: PORTAL-001/S-34 에이전트가 먼저 보내는 메시지의 응답은 디버그 로그만 남긴다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-34")]
    [InlineData("register")]
    [InlineData("unregister")]
    [InlineData("heartbeat")]
    public async Task Receive_AckOfAgentMessage_LogsDebugOnly(string type)
    {
        // Given
        using var rig = new PortalRig(DebugLogging());
        await rig.StartConnectedAsync();
        var warningsBefore = rig.Log.Warnings.Count + rig.Log.Errors.Count;
        // When
        rig.Portal.Latest!.Inject($$$"""{"messageType":"{{{type}}}","data":{"result":"ok"}}""");
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.Log.CountOf("DBG", $"포털 응답을 받았습니다: {type}") == 1));
        Assert.Single(Sent(rig));
        Assert.Equal(warningsBefore, rig.Log.Warnings.Count + rig.Log.Errors.Count);
    }

    // Scenario: PORTAL-001/S-35 모르는 메시지는 경고만 남기고 연결을 유지한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-35")]
    public async Task Receive_UnknownType_WarnsAndKeepsAnsweringHealth()
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        // When
        rig.Portal.Latest!.Inject("""{"messageType":"agent_restart"}""");
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.Log.CountOf("WRN", "알 수 없는 포털 메시지를 무시합니다: agent_restart") == 1));
        Assert.Single(Sent(rig));
        rig.Portal.Latest!.Inject("""{"messageType":"health"}""");
        Assert.True(PortalRig.WaitUntil(() => Sent(rig).Count == 2));
        Assert.Equal("health", PortalProbe.Type(Sent(rig)[1]));
    }

    // Scenario: PORTAL-001/S-41 에이전트는 event_failure를 보내지 않고 정해진 종류만 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-41")]
    public async Task Run_WithLossesAndStop_SendsOnlyKnownTypesWithoutDroppedCount()
    {
        // Given
        var transport = new FakeEventTransport { OnFirstCall = FakeEventTransport.FirstCallBehavior.Throw };
        using var rig = new PortalRig(new PortalRigOptions { Settings = PortalLossDriver.Settings, Transport = transport });
        await rig.StartConnectedAsync();
        await PortalLossDriver.ProduceAsync(rig, dllEventsLost: 5);
        rig.Portal.Latest!.Inject("""{"messageType":"health"}""");
        rig.Portal.Latest!.Inject("""{"messageType":"event_failure"}""");
        // When
        rig.AdvanceSeconds(90);
        rig.StopWithoutAdvancing();
        // Then
        var legacy = PortalSamples.FixtureLines("legacy-types.txt");
        var messages = Sent(rig);
        Assert.All(messages, text => Assert.Contains(PortalProbe.Type(text), AllowedTypes));
        Assert.DoesNotContain(messages, text => legacy.Contains(PortalProbe.Type(text)));
        Assert.DoesNotContain(messages, text => text.Contains("droppedCount", StringComparison.Ordinal));
        Assert.True(PortalProbe.OfType(messages, "heartbeat").Count() >= 3);
    }

    // Scenario: PORTAL-001/S-43 상한을 넘는 메시지가 오면 1009로 닫고 다시 연결한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-43")]
    public async Task Receive_MessageOverLimit_ClosesWith1009AndReconnects()
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        var first = rig.Portal.Latest!;
        var overLimitAt = rig.Clock.GetUtcNow();
        // When
        first.InjectFragments(new byte[5242881], new byte[5242880]);
        // Then
        Assert.True(PortalRig.WaitUntil(() => first.ClosedByAgent is not null));
        Assert.Equal(1009, first.ClosedByAgent!.Code);
        Assert.True(PortalRig.WaitUntil(() => rig.Log.CountOf("WRN", "포털 연결이 끊겼습니다: 메시지 상한 초과 (1.0초 뒤 다시 연결)") == 1));
        Assert.Equal(1, rig.Log.CountOf("WRN", "포털 메시지가 상한 10485760바이트를 넘어 연결을 닫습니다"));
        rig.AdvanceSeconds(1);
        Assert.True(rig.WaitForConnection(2));
        Assert.Equal(TimeSpan.FromSeconds(1), rig.Portal.Handshakes[1].At - overLimitAt);
        Assert.Equal("register", PortalProbe.Type(rig.Portal.Connections[1].Sent[0]));
    }

    // Scenario: PORTAL-001/S-44 heartbeat와 health 응답을 같은 순간에 보내도 프레임이 섞이지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-44")]
    public async Task Send_HeartbeatAndHealthAtSameMoment_NeverOverlap()
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        var connection = rig.Portal.Latest!;
        connection.SplitSends = true;
        rig.AdvanceSeconds(29);
        // When
        connection.Inject("""{"messageType":"health"}""");
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        // Then
        Assert.True(PortalRig.WaitUntil(() => connection.Sent.Count >= 3));
        Assert.False(connection.Overlapped);
        var types = connection.MessageTypes().Skip(1).Order().ToArray();
        Assert.Equal(["health", "heartbeat"], types);
    }

    // Scenario: PORTAL-001/S-51 health 요청에 같은 이름으로 한 번 응답한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-51")]
    [InlineData("""{"messageType":"health"}""")]
    [InlineData("""{"messageType":"health","data":{}}""")]
    [InlineData("""{"messageType":"health","data":{"detail":true}}""")]
    public async Task Receive_HealthRequest_AnswersOnceWithHealth(string request)
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        // When
        rig.Portal.Latest!.Inject(request);
        // Then
        Assert.True(PortalRig.WaitUntil(() => Sent(rig).Count == 2));
        Thread.Sleep(100);
        Assert.Equal(2, Sent(rig).Count);
        var answer = Sent(rig)[1];
        Assert.Equal("health", PortalProbe.Type(answer));
        Assert.Equal("""{"success":true,"message":""}""", PortalProbe.Payload(answer).GetProperty("header").GetRawText());
        Assert.Equal("running", PortalProbe.PayloadText(answer, "status"));
    }
}
