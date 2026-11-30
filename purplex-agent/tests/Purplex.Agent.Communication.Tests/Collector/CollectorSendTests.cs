using Grpc.Core;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Communication.Collector;
using static Purplex.Agent.Communication.Tests.Collector.TransportRig;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>라운드 로빈, 다음 노드로 넘기기, 시간 제한, 보낼 노드가 없을 때(COLL-001 BR-43~BR-48, BR-52, BR-54). 노드는 메모리 gRPC 호출 가짜다.</summary>
public sealed class CollectorSendTests
{
    // Scenario: COLL-001/S-30 정상 노드 셋에 돌아가며 보내고 채널마다 따로 센다
    [Fact]
    [Trait("Scenario", "COLL-001/S-30")]
    public async Task SendAsync_ThreeHealthyNodes_RotatesPerChannelSeparately()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A, B, C);
        rig.Targets(CollectorChannel.Rpc, A, B, C);
        var results = new List<SendResult>();

        foreach (var item in new[] { Ldap(0), Ldap(1), Ldap(2), Ldap(3), Rpc(0), Rpc(1), Ldap(4), Ldap(5) })
        {
            results.Add(await rig.SendAsync(item));
        }

        Assert.Equal([A, B, C, A, B, C], rig.LdapDestinations());
        Assert.Equal([A, B], rig.RpcDestinations());
        Assert.All(results, result => Assert.Equal(SendResultKind.Sent, result.Kind));
    }

    // Scenario: COLL-001/S-31 고른 노드가 끊기면 같은 이벤트를 다음 노드로 넘긴다
    [Fact]
    [Trait("Scenario", "COLL-001/S-31")]
    public async Task SendAsync_ChosenNodeBreaks_SendsSameEventToNextNode()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A, B, C);
        rig.Links.Node(B).WriteFailure = new RpcException(new Status(StatusCode.Unavailable, "connection reset"));

        var first = await rig.SendAsync(Ldap(0));
        var second = await rig.SendAsync(Ldap(1));

        Assert.Equal((SendResultKind.Sent, SendResultKind.Sent), (first.Kind, second.Kind));
        Assert.Equal([A, C], rig.LdapDestinations());
        Assert.Equal(["e0", "e1"], rig.Links.Deliveries.Select(delivery => AsLdap(delivery.Message).Dn));
        var toB = AsLdap(Assert.Single(rig.Links.Node(B).FailedWrites));
        Assert.Equal("e1", toB.Dn);
        Assert.Equal(toB.MessageId, AsLdap(rig.Links.Deliveries[1].Message).MessageId);
        Assert.Equal(1, rig.Log.Warnings.Count(line => line == $"Collector로 보내지 못했습니다: LDAP gRPC {B}: gRPC Unavailable: connection reset"));
    }

    // Scenario: COLL-001/S-32 쓰기가 5000ms 안에 끝나지 않으면 다음 노드로 넘긴다
    [Fact]
    [Trait("Scenario", "COLL-001/S-32")]
    public async Task SendAsync_WriteHangs_TimesOutAfterFiveSecondsAndUsesNextNode()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A, B);
        rig.Links.Node(A).HangWrite = true;

        var result = await rig.SendWhileAdvancingAsync(Ldap(0), TimeSpan.FromMilliseconds(5000));

        Assert.Equal(SendResultKind.Sent, result.Kind);
        Assert.Equal([B], rig.LdapDestinations());
        Assert.Contains($"Collector로 보내지 못했습니다: LDAP gRPC {A}: 쓰기 시간 초과 (5000ms)", rig.Log.Warnings);
        Assert.True(WaitUntil(() => rig.Links.Node(A).Streams.Single().End == MemoryStreamEnd.Abandoned));
    }

    // Scenario: COLL-001/S-33 연결이 5000ms 안에 맺어지지 않으면 실패다
    [Fact]
    [Trait("Scenario", "COLL-001/S-33")]
    public async Task SendAsync_ConnectHangs_FailsWithConnectTimeout()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A);
        rig.Links.Node(A).HangConnect = true;

        var result = await rig.SendWhileAdvancingAsync(Ldap(0), TimeSpan.FromMilliseconds(5000));

        Assert.Equal(new SendResult(SendResultKind.Retryable, "연결 시간 초과 (5000ms)"), result);
    }

    // Scenario: COLL-001/S-35 보낼 노드가 없으면 네트워크를 쓰지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-35")]
    public async Task SendAsync_AllTargetsPaused_ReturnsRetryableWithoutConnectingOrCounting()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A, B);
        rig.Links.Node(A).RefuseConnect = true;
        rig.Links.Node(B).RefuseConnect = true;
        await rig.SendAsync(Ldap(0));
        var attempts = (rig.ConnectAttempts(A, B), rig.Links.Requests.Count);
        var failures = rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap);

        var result = await rig.SendAsync(Ldap(1));

        Assert.Equal(new SendResult(SendResultKind.Retryable, "모든 Collector가 다시 연결을 기다리는 중입니다"), result);
        Assert.Equal(attempts, (rig.ConnectAttempts(A, B), rig.Links.Requests.Count));
        Assert.Equal(failures, rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap));
    }

    // Scenario: COLL-001/S-35 보낼 노드가 없으면 네트워크를 쓰지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-35")]
    public async Task SendAsync_NoTargets_ReturnsRetryableAndCountsOneAttempt()
    {
        await using var rig = new TransportRig();

        var result = await rig.SendAsync(Ldap(0));

        Assert.Equal(new SendResult(SendResultKind.Retryable, "연결할 Collector가 없습니다"), result);
        Assert.Empty(rig.Links.Requests);
        Assert.Equal(1, rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap));
    }

    // Scenario: COLL-001/S-37 LDAP 스트림과 RPC 스트림은 노드 하나의 연결을 나눠 쓴다
    [Fact]
    [Trait("Scenario", "COLL-001/S-37")]
    public async Task SendAsync_LdapAndRpcToSameNode_ShareOneConnection()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A);
        rig.Targets(CollectorChannel.Rpc, A);

        await rig.SendAsync(Ldap(0));
        await rig.SendAsync(Rpc(0));

        var node = rig.Links.Node(A);
        Assert.Equal(1, node.Links);
        Assert.Equal([LdapMethod, RpcMethod], node.Streams.Select(stream => stream.Method).Order(StringComparer.Ordinal));
    }

    // Scenario: COLL-001/S-38 어떤 예외든 스트림을 버리고 다음에 새로 연다
    [Theory]
    [Trait("Scenario", "COLL-001/S-38")]
    [InlineData("RpcException(Unavailable)")]
    [InlineData("RpcException(Internal)")]
    [InlineData("IOException")]
    [InlineData("InvalidOperationException")]
    [InlineData("ObjectDisposedException")]
    public async Task SendAsync_FirstWriteThrowsAnyException_AbandonsStreamAndOpensNewOne(string kind)
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);
        node.WriteFailure = kind switch
        {
            "RpcException(Unavailable)" => new RpcException(new Status(StatusCode.Unavailable, "down")),
            "RpcException(Internal)" => new RpcException(new Status(StatusCode.Internal, "broken")),
            "IOException" => new IOException("reset"),
            "InvalidOperationException" => new InvalidOperationException("bad state"),
            _ => new ObjectDisposedException("stream"),
        };
        await rig.SendAsync(Ldap(0));
        node.WriteFailure = null;
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1000));

        var result = await rig.SendAsync(Ldap(1));

        Assert.Equal(SendResultKind.Sent, result.Kind);
        Assert.Equal(2, node.Streams.Count);
        Assert.Equal(MemoryStreamEnd.Abandoned, node.Streams[0].End);
        Assert.Equal("e1", AsLdap(Assert.Single(node.Streams[1].Messages)).Dn);
    }

    // Scenario: COLL-001/S-28 전송 대상은 TopologyRefreshIntervalSec 안에 반영하고 비어 있으면 바로 반영한다
    [Fact]
    [Trait("Scenario", "COLL-001/S-28")]
    public async Task UseTargets_NodeRemoved_KeepsRemainingStreamAndClosesRemovedWithoutFailure()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A, B);
        await rig.SendAsync(Ldap(0));
        await rig.SendAsync(Ldap(1));

        rig.Targets(CollectorChannel.Ldap, B, C);
        await rig.SendAsync(Ldap(2));
        await rig.SendAsync(Ldap(3));

        Assert.True(WaitUntil(() => rig.Links.Node(A).Streams.Single().End == MemoryStreamEnd.Completed));
        Assert.Single(rig.Links.Node(B).Streams);
        Assert.Equal(MemoryStreamEnd.Open, rig.Links.Node(B).Streams[0].End);
        Assert.Single(rig.Links.Node(C).Streams);
        Assert.Equal(0, rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap));
    }

    // Scenario: COLL-001/S-56 보낸 이벤트만 남기고 기록 실패는 전송에 영향이 없다
    [Fact]
    [Trait("Scenario", "COLL-001/S-56")]
    public async Task SendAsync_RawModeMixedResults_RecordsOnlySentEventsWithEmptyMessageId()
    {
        await using var rig = new TransportRig(new CollectorTransportSettings { OutputMode = CollectorOutputMode.Raw });
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);

        var first = await rig.SendAsync(Ldap(0));
        node.WriteFailure = new IOException("reset");
        var second = await rig.SendAsync(Ldap(1));
        node.WriteFailure = null;
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1000));
        var third = await rig.SendAsync(Ldap(2));

        Assert.Equal([SendResultKind.Sent, SendResultKind.Retryable, SendResultKind.Sent], new[] { first.Kind, second.Kind, third.Kind });
        Assert.Equal(2, rig.SentLog.Records.Count);
        Assert.All(rig.SentLog.Records, record => Assert.Equal((CollectorChannel.Ldap, string.Empty, "LDAP_SEARCH_CALL", A), (record.Channel, record.MessageId, record.EventType, record.NodeAddress)));
    }

    // Scenario: COLL-001/S-19 4,194,304바이트를 넘는 메시지는 보내지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-19")]
    public async Task SendAsync_MessageOneByteOverLimit_ReturnsUnsendableWithoutWritingOrLoggingContent()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A);
        var builder = new CollectorMessageBuilder(CollectorOutputMode.Enriched, CollectorSamples.AgentIp);
        var entry = CollectorSamples.LdapEntry("search-blocked") with { Filter = string.Empty };
        var baseSize = CollectorMessageWire.ToWire(builder.Build(CollectorSamples.Normalize(entry))).CalculateSize();
        var filter = new string('f', 4194305 - baseSize - 5);
        var item = CollectorSamples.Normalize(entry with { Filter = filter });

        var result = await rig.SendAsync(item);

        Assert.Equal(new SendResult(SendResultKind.Unsendable, "메시지가 상한 4194304바이트를 넘음 (4194305바이트)"), result);
        Assert.Empty(rig.Links.Deliveries);
        Assert.Empty(rig.Links.Node(A).FailedWrites);
        Assert.Contains("너무 큰 이벤트를 Collector로 보내지 않았습니다: LDAP gRPC LDAP_SEARCH_CALL (4194305바이트, 상한 4194304)", rig.Log.Warnings);
        Assert.DoesNotContain(rig.Log.All, line => line.Contains(filter[..64], StringComparison.Ordinal));
    }
}
