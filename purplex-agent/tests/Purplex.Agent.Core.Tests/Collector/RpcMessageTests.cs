using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>RPC 이벤트를 Collector로 보낼 값으로 바꾸기(COLL-001 BR-19, BR-21~BR-28, 4.4·4.5절).</summary>
public sealed class RpcMessageTests
{
    private const string Proto = "RpcEvent";

    private static CollectorMessage Build(NormalizedEvent item, CollectorOutputMode mode = CollectorOutputMode.Enriched) =>
        new CollectorMessageBuilder(mode, CollectorSamples.AgentIp).Build(item);

    private static RpcEventEntry Call(string operation = "call", string action = "Allowed") => new()
    {
        Operation = operation,
        Action = action,
        NativeEventId = 1,
        Timestamp = 1700000000000,
    };

    // Scenario: COLL-001/S-11 RPC 이벤트를 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-11")]
    [InlineData("call-blocked-tcp", CollectorOutputMode.Enriched, "rpc-call-blocked-tcp")]
    [InlineData("call-blocked-tcp", CollectorOutputMode.Raw, "rpc-call-blocked-tcp")]
    [InlineData("call-ipv6", CollectorOutputMode.Enriched, "rpc-call-ipv6")]
    [InlineData("dll-counters", CollectorOutputMode.Enriched, "rpc-dll-counters")]
    public void Build_RpcSample_MatchesExampleRegardlessOfMode(string input, CollectorOutputMode mode, string expected)
    {
        var item = CollectorSamples.Rpc(input);

        var message = Build(item, mode);

        Assert.Equal(CollectorChannel.Rpc, message.Channel);
        CollectorSamples.AssertMatches(expected, CollectorMessageText.Renderer(message, Proto));
    }

    // Scenario: COLL-001/S-15 RPC Operation을 event_type으로 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-15")]
    [InlineData("call", "Allowed", "RPC_CALL")]
    [InlineData("call", "Blocked", "RPC_CALL")]
    [InlineData("protection_added", "Allowed", "PROTECTION_ADDED")]
    [InlineData("protection_removed", "Allowed", "PROTECTION_REMOVED")]
    [InlineData("config_updated", "Allowed", "CONFIG_UPDATED")]
    [InlineData("config_rejected", "Allowed", "CONFIG_REJECTED")]
    [InlineData("dll_counters", "Allowed", "DLL_COUNTERS")]
    public void Build_RpcOperation_MapsToEventType(string operation, string action, string eventType)
    {
        var item = CollectorSamples.Normalize(Call(operation, action));

        var message = Build(item);

        Assert.Equal(eventType, message.Text(5));
    }

    // Scenario: COLL-001/S-16 인증 번호를 이름으로 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-16")]
    [InlineData(1, 0, "NONE", "NONE")]
    [InlineData(2, 9, "CONNECT", "NEGOTIATE")]
    [InlineData(3, 10, "CALL", "WINNT")]
    [InlineData(4, 14, "PKT", "GSS_SCHANNEL")]
    [InlineData(5, 16, "PKT_INTEGRITY", "KERBEROS")]
    [InlineData(6, 30, "PKT_PRIVACY", "30")]
    [InlineData(0, -1, "UNKNOWN", "UNKNOWN")]
    [InlineData(-1, 16, "UNKNOWN", "KERBEROS")]
    [InlineData(7, 10, "UNKNOWN", "WINNT")]
    public void Build_AuthenticationNumbers_SendsNames(long level, long service, string levelName, string serviceName)
    {
        var item = CollectorSamples.Normalize(Call() with { AuthnLevel = level, AuthnSvc = service });

        var message = Build(item);

        Assert.Equal(levelName, message.Text(20));
        Assert.Equal(serviceName, message.Text(21));
    }

    // Scenario: COLL-001/S-17 판정, 심각도, 맞은 규칙 이름
    [Theory]
    [Trait("Scenario", "COLL-001/S-17")]
    [InlineData("Blocked", "DRSUAPI 차단", "block", "Warning")]
    [InlineData("Allowed", "IPv6 허용", "allow", "Information")]
    [InlineData("Allowed", "", "allow", "Information")]
    public void Build_RpcActionAndRuleName_SendsVerdictLevelAndName(string action, string name, string verdict, string level)
    {
        var item = CollectorSamples.Normalize(Call(action: action) with { MatchedRuleName = name });

        var message = Build(item);

        Assert.Equal(verdict, message.Text(30));
        Assert.Equal(level, message.Text(31));
        Assert.Equal(name, message.Text(32));
    }
}
