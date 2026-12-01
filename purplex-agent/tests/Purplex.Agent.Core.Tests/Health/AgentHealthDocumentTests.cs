using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 상태 파일 바이트(HEALTH-001 4.2절, BR-15, BR-25). 계약(Core.Health): <c>AgentHealthDocument.Write(AgentHealth) → byte[]</c>.
/// 예시 파일과 바이트로 비교한다(4.8절).
/// </summary>
public sealed class AgentHealthDocumentTests
{
    private static readonly string[] Secrets = ["tok-123456", "CN=Admin", "(objectClass=user)"];

    private static string[] KeysOf(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes);
        return [.. document.RootElement.EnumerateObject().Select(property => property.Name)];
    }

    // Scenario: HEALTH-001/S-24 사유가 없는 상태 정보는 예시 파일과 바이트가 같다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-24")]
    public void Write_RunningExample_EqualsFixtureBytesWithSpecKeyOrder()
    {
        var bytes = AgentHealthDocument.Write(HealthSamples.Running);

        Assert.Equal(HealthSamples.FileBytes("agent-status-running.json"), bytes);
        Assert.Equal(HealthSamples.Keys, KeysOf(bytes));
    }

    // Scenario: HEALTH-001/S-25 사유가 있는 상태 정보는 한글을 그대로 쓰고 예시 파일과 바이트가 같다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-25")]
    public void Write_FailExample_EqualsFixtureBytesWithoutEscapedHangul()
    {
        var bytes = AgentHealthDocument.Write(HealthSamples.Example);

        Assert.Equal(HealthSamples.FileBytes("agent-status-fail.json"), bytes);
        Assert.DoesNotContain("\\u", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
    }

    // Scenario: HEALTH-001/S-25 사유가 있는 상태 정보는 한글을 그대로 쓰고 예시 파일과 바이트가 같다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-25")]
    public void Write_MissingTimesAndSpecialCharacters_WritesEmptyTextAndJsonEscapes()
    {
        var health = HealthSamples.Running with
        {
            LastEventAt = null,
            LastRuleDeployedAt = null,
            Reasons = ["RPC protection not injected: a\"b\\c"],
            Timestamp = new DateTimeOffset(2026, 12, 1, 18, 0, 30, 999, TimeSpan.FromHours(9)),
        };

        var text = Encoding.UTF8.GetString(AgentHealthDocument.Write(health));

        Assert.Contains("\"lastEventAt\":\"\"", text, StringComparison.Ordinal);
        Assert.Contains("\"lastRuleDeployedAt\":\"\"", text, StringComparison.Ordinal);
        Assert.Contains("\"reasons\":[\"RPC protection not injected: a\\\"b\\\\c\"]", text, StringComparison.Ordinal);
        Assert.Contains("\"timestamp\":\"2026-12-01T09:00:30Z\"", text, StringComparison.Ordinal);
    }

    // Scenario: HEALTH-001/S-38 상태 파일에는 토큰과 이벤트 내용이 없다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-38")]
    public void Write_ComposedAfterBlockedEvent_HasOnlySpecKeysAndNoSecretsOrEventContent()
    {
        var rig = new HealthComposerRig();
        rig.Runtime.RecordGeneral(blocked: true);

        var bytes = AgentHealthDocument.Write(rig.Compose());

        var text = Encoding.UTF8.GetString(bytes);
        Assert.All(Secrets, secret => Assert.DoesNotContain(secret, text, StringComparison.Ordinal));
        Assert.Equal(HealthSamples.Keys, KeysOf(bytes));
    }
}
