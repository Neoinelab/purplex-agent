using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 지표 텍스트와 그 값의 원천(HEALTH-001 BR-47, BR-48, 4.5절).
/// 계약(Core.Health): <c>HealthMetricFigures(long LdapPending, long RpcPending, double LdapQueueSizeMb, long LdapWriteErrors)</c>와 <c>Zero</c>,
/// <c>MetricsText.Write(HealthMetricFigures) → byte[]</c>, <c>AgentHealth.Metrics</c>, <c>HealthMetricsBoard.Current</c>(판정이 바꾼 마지막 값).
/// </summary>
public sealed class MetricsTextTests
{
    // Scenario: HEALTH-001/S-50 지표 텍스트는 예시 파일과 바이트가 같다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-50")]
    public void Write_ExampleFigures_EqualsFixtureBytesEndingWithNewline()
    {
        var bytes = MetricsText.Write(new HealthMetricFigures(12, 0, 0, 0));

        Assert.Equal(HealthSamples.Utf8(HealthSamples.FileText("metrics.txt") + "\n"), bytes);
        Assert.Equal((byte)'\n', bytes[^1]);
    }

    // Scenario: HEALTH-001/S-50 지표 텍스트는 예시 파일과 바이트가 같다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-50")]
    public void Write_FractionalSize_UsesSpecRounding()
    {
        var text = System.Text.Encoding.UTF8.GetString(MetricsText.Write(new HealthMetricFigures(1, 2, 3.5, 4)));

        Assert.Contains("\npurplex_ldap_queue_size_mb 3.5\n", text, StringComparison.Ordinal);
        Assert.Contains("\npurplex_ldap_queue_write_errors_total 4\n", text, StringComparison.Ordinal);
        Assert.EndsWith("\npurplex_rpc_queue_pending 2\n", text, StringComparison.Ordinal);
    }

    // Scenario: HEALTH-001/S-51 지표 값은 마지막 판정에서 꺼내고 두 pending의 합은 pendingQueueCount다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-51")]
    [InlineData(ProtectionMode.Both, 12, 8, 5, 20)]
    [InlineData(ProtectionMode.Ldap, 12, 0, 5, 12)]
    public async Task RunAsync_NumbersChangeAfterJudgement_MetricsKeepJudgementValues(ProtectionMode mode, long lp, long rp, long we, long sum)
    {
        var composer = new HealthComposerRig();
        composer.Queues.Channels[EventOrigin.Ldap] = new ChannelQueueReading(7, 2, 3, 5, 0);
        if (mode == ProtectionMode.Both)
        {
            composer.Queues.Channels[EventOrigin.Rpc] = new ChannelQueueReading(3, 1, 4, 0, 0);
        }
        else
        {
            composer.Queues.Channels.Remove(EventOrigin.Rpc);
        }

        var rig = new HealthRoundRig { Composer = composer.Composer(mode) };
        var round = rig.Create();
        var beforeJudgement = rig.Metrics.Current;
        await rig.RunAt(round, 0);

        composer.Queues.Channels[EventOrigin.Ldap] = new ChannelQueueReading(70, 20, 30, 50, 0);
        var figures = rig.Metrics.Current;

        Assert.Equal(HealthMetricFigures.Zero, beforeJudgement);
        Assert.Equal((lp, rp, we), (figures.LdapPending, figures.RpcPending, figures.LdapWriteErrors));
        Assert.Equal(sum.ToString(System.Globalization.CultureInfo.InvariantCulture), rig.LastWritten("pendingQueueCount"));
    }
}
