using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using static Purplex.Agent.Communication.Tests.Collector.TransportRig;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>
/// 연결 만들기에서 예외가 나도 노드 시도 실패(C8)로 다루고 다음 노드로 넘긴다(COLL-001 BR-84, BR-44~BR-47).
/// 메모리 gRPC 호출 가짜는 제품의 GrpcChannel처럼 URL이 되지 못하는 주소에서 연결 만들기가 예외를 던진다.
/// </summary>
public sealed class CollectorBadAddressTests
{
    // 운영자가 ip 칸에 포트까지 적으면 찾은 목록의 주소가 이렇게 된다.
    private const string Bad = "http://10.0.80.11:3030:3030";
    private const string Disconnected = "Collector disconnected after 3 consecutive attempts: LDAP gRPC - UriFormatException: ";

    private static async Task<(SendResult? Result, Exception? Thrown)> SendCatchingAsync(TransportRig rig, NormalizedEvent item)
    {
        SendResult? result = null;
        var thrown = await Record.ExceptionAsync(async () => result = await rig.SendAsync(item));
        return (result, thrown);
    }

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-73")]
    public async Task SendAsync_OnlyTargetCannotBuildLink_ReturnsRetryableC8AndCountsFailure()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, Bad);

        var (result, thrown) = await SendCatchingAsync(rig, Ldap(0));

        Assert.Null(thrown);
        Assert.Equal(SendResultKind.Retryable, result!.Kind);
        Assert.StartsWith("UriFormatException: ", result.Cause, StringComparison.Ordinal);
        Assert.Equal(1, rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap));
        Assert.Contains(rig.Log.Warnings, line => line.StartsWith($"Collector로 보내지 못했습니다: LDAP gRPC {Bad}: UriFormatException: ", StringComparison.Ordinal));
    }

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-73")]
    public async Task SendAsync_FirstTargetCannotBuildLink_SendsSameEventToNextNode()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, Bad, B);

        var (result, thrown) = await SendCatchingAsync(rig, Ldap(0));

        Assert.Null(thrown);
        Assert.Equal(SendResultKind.Sent, result!.Kind);
        Assert.Equal([B], rig.LdapDestinations());
        Assert.Equal("e0", AsLdap(Assert.Single(rig.Links.Deliveries).Message).Dn);
    }

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-73")]
    public async Task SendAsync_OnlyTargetCannotBuildLinkThreeTimes_TurnsOnDisconnectedReason()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, Bad);

        foreach (var number in new[] { 0, 1, 2 })
        {
            var (_, thrown) = await SendCatchingAsync(rig, Ldap(number));
            Assert.Null(thrown);
            // 쉬는 시간(1초, 2초)이 지나야 같은 노드를 다시 시도한다.
            rig.Clock.Advance(TimeSpan.FromSeconds(5));
        }

        Assert.Equal(3, rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap));
        Assert.Contains(rig.Reasons.Current, reason => reason.StartsWith(Disconnected, StringComparison.Ordinal));
    }

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-73")]
    public async Task AskAsync_AddressCannotBuildLink_ReturnsC8FailureInsteadOfThrowing()
    {
        var source = new GrpcCollectorMemberSource(new MemoryCollectorLinks(new ManualTimeProvider()), new CollectorCredentialFiles(new CollectorTlsSettings(), new Purplex.Agent.Core.Tests.Fakes.ListAgentLog()));
        CollectorMemberAnswer? answer = null;

        var thrown = await Record.ExceptionAsync(async () => answer = await source.AskAsync(Bad, CancellationToken.None));

        Assert.Null(thrown);
        Assert.Null(answer!.Members);
        Assert.StartsWith("UriFormatException: ", answer.Failure, StringComparison.Ordinal);
    }
}
