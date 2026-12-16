using Grpc.Core;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Collector;
using static Purplex.Agent.Communication.Tests.Collector.TransportRig;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>스트림 교체와 배경 닫기(COLL-001 BR-51). 노드는 메모리 gRPC 호출 가짜다.</summary>
public sealed class CollectorStreamTests
{
    private static CollectorTransportSettings Settings(int maxMessages = 10000, int maxAgeMinutes = 60) => new()
    {
        AgentIp = CollectorSamples.AgentIp,
        StreamMaxMessages = maxMessages,
        StreamMaxAgeMinutes = maxAgeMinutes,
    };

    // Scenario: COLL-001/S-39 GrpcStreamMaxMessages에 이르면 스트림을 닫는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-39")]
    public async Task SendAsync_SevenEventsWithMaxThree_UsesStreamsOfThreeThreeOne()
    {
        await using var rig = new TransportRig(Settings(maxMessages: 3));
        rig.Targets(CollectorChannel.Ldap, A);

        for (var number = 0; number < 7; number++)
        {
            await rig.SendAsync(Ldap(number));
        }

        var closed = $"Collector 스트림을 닫았습니다: LDAP gRPC {A} (보냄 3, 받음 3, 실패 0)";
        Assert.True(WaitUntil(() => rig.Log.Infos.Count(line => line == closed) == 2));
        Assert.Equal([3, 3, 1], rig.Links.Node(A).Streams.Select(stream => stream.Messages.Count));
    }

    // Scenario: COLL-001/S-40 GrpcStreamMaxAgeMinutes가 지나면 다음 쓰기 전에 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-40")]
    [InlineData(3599999, 1)]
    [InlineData(3600000, 2)]
    public async Task SendAsync_AfterStreamAge_ReplacesStreamOnlyFromSixtyMinutes(int afterMs, int streams)
    {
        await using var rig = new TransportRig(Settings(maxAgeMinutes: 60));
        rig.Targets(CollectorChannel.Ldap, A);
        await rig.SendAsync(Ldap(0));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(afterMs));

        await rig.SendAsync(Ldap(1));

        var node = rig.Links.Node(A);
        Assert.Equal(streams, node.Streams.Count);
        Assert.Equal("e1", AsLdap(node.Streams[^1].Messages[^1]).Dn);
    }

    // Scenario: COLL-001/S-41 닫기 응답에 따라 경고하고 닫기는 보내기를 막지 않는다
    [Theory]
    [Trait("Scenario", "COLL-001/S-41")]
    [InlineData(1L, 1L)]
    [InlineData(1L, 0L)]
    public async Task SendAsync_CloseReportsShortfall_WarnsWithCountsAndKeepsSending(long accepted, long failed)
    {
        await using var rig = new TransportRig(Settings(maxMessages: 2));
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);
        node.Summary = (accepted, failed);
        var start = rig.Clock.GetUtcNow();

        var results = new[] { await rig.SendAsync(Ldap(0)), await rig.SendAsync(Ldap(1)), await rig.SendAsync(Ldap(2)) };

        var counts = $"(보냄 2, 받음 {accepted}, 실패 {failed})";
        Assert.True(WaitUntil(() => rig.Log.Infos.Contains($"Collector 스트림을 닫았습니다: LDAP gRPC {A} {counts}")));
        Assert.True(WaitUntil(() => rig.Log.Warnings.Contains($"Collector가 일부 이벤트를 받지 못했습니다: LDAP gRPC {A} {counts}")));
        Assert.Equal(start, node.Streams[1].OpenedAt);
        Assert.Equal("e2", AsLdap(Assert.Single(node.Streams[1].Messages)).Dn);
        Assert.All(results, result => Assert.Equal(SendResultKind.Sent, result.Kind));
    }

    // Scenario: COLL-001/S-41 닫기 응답에 따라 경고하고 닫기는 보내기를 막지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-41")]
    public async Task SendAsync_CollectorClosedFirstAndWriteFails_WarnsWithCountsAndResendsToNextNode()
    {
        await using var rig = new TransportRig(Settings(maxMessages: 100));
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);
        await rig.SendAsync(Ldap(0));
        node.Summary = (0, 0);
        node.Streams[0].CloseFromServer();
        await node.Streams[0].Response!;
        node.WriteFailure = new RpcException(new Status(StatusCode.Unavailable, "server closed"));

        var result = await rig.SendAsync(Ldap(1));

        Assert.Equal(SendResultKind.Retryable, result.Kind);
        Assert.Contains($"Collector가 일부 이벤트를 받지 못했습니다: LDAP gRPC {A} (보냄 1, 받음 0, 실패 0)", rig.Log.Warnings);
    }

    // Scenario: COLL-001/S-41 닫기 응답에 따라 경고하고 닫기는 보내기를 막지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-41")]
    public async Task SendAsync_WriteFailsBeforeAnyCloseAnswer_DoesNotWarnAboutCounts()
    {
        await using var rig = new TransportRig(Settings(maxMessages: 100));
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);
        await rig.SendAsync(Ldap(0));
        node.WriteFailure = new IOException("reset");

        await rig.SendAsync(Ldap(1));

        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("Collector가 일부 이벤트를 받지 못했습니다", StringComparison.Ordinal));
    }

    // Scenario: COLL-001/S-41 닫기 응답에 따라 경고하고 닫기는 보내기를 막지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-41")]
    public async Task SendAsync_CloseNeverAnswers_KeepsSendingAndWarnsAfterTenSeconds()
    {
        await using var rig = new TransportRig(Settings(maxMessages: 2));
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);
        node.HangClose = true;
        var start = rig.Clock.GetUtcNow();

        var results = new[] { await rig.SendAsync(Ldap(0)), await rig.SendAsync(Ldap(1)), await rig.SendAsync(Ldap(2)) };
        Assert.True(WaitUntil(() => rig.Clock.HasTimerDueAt(start + TimeSpan.FromMilliseconds(10000))), "닫기 응답 대기 타이머가 걸리지 않았습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(10000));

        Assert.True(WaitUntil(() => rig.Log.Warnings.Contains($"Collector 스트림 닫기를 마치지 못했습니다: LDAP gRPC {A}: 응답 시간 초과 (10000ms)")));
        Assert.Equal(start, node.Streams[1].OpenedAt);
        Assert.Equal("e2", AsLdap(Assert.Single(node.Streams[1].Messages)).Dn);
        Assert.All(results, result => Assert.Equal(SendResultKind.Sent, result.Kind));
    }
}
