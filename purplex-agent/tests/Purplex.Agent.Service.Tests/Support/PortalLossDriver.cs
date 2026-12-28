using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 실제 LDAP·RPC 이벤트 처리 부품에 줄을 넣어 BR-52의 유실을 만든다. 시험이 PipeEventBufferCapacity=1, MaxEventsPerSecond=1,
/// MaxQueueItems=2로 시작한 호스트에서만 정해진 수가 나온다(<see cref="Settings"/>).
/// 만드는 유실: 수신 버퍼 가득 1, 읽지 못한 LDAP 줄 1, 처리 상한 초과 2, 전송 창구의 보낼 수 없음 1, 읽지 못한 RPC 줄 1 = 6건.
/// 메모리 큐 넘침 1건은 WAL이 받아 유실이 아니다(PIPE-001 BR-6). 전송 창구 예외도 WAL에 들어가 유실이 아니므로 시험이 보낼 수 없음을 돌려주는 전송 창구를 넘긴다.
/// </summary>
public static class PortalLossDriver
{
    public const int ExpectedLosses = 6;

    private static readonly byte[] Garbage = Encoding.UTF8.GetBytes("not json");

    public static IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["PipeEventBufferCapacity"] = "1",
        ["MaxEventsPerSecond"] = "1",
        ["MaxQueueItems"] = "2",
    };

    public static async Task ProduceAsync(PortalRig rig, long dllEventsLost)
    {
        var producer = rig.Get<EventProducer>();
        var line = LdapEvents.SearchLine();
        producer.Accept(LdapEvents.CountersLine(0, dllEventsLost, 0, 0, 0));
        producer.Accept(line);
        producer.Accept(line);
        producer.ProcessAvailable();
        for (var denied = 0; denied < 2; denied++)
        {
            producer.Accept(line);
            producer.ProcessAvailable();
        }

        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        producer.Accept(line);
        producer.ProcessAvailable();
        producer.Accept(Garbage);
        rig.Get<IRpcConnectionSource>().OpenConnection(1234).Accept(Garbage);
        await DrainWithFailingTransportAsync(rig);
    }

    /// <summary>LDAP 이벤트 <paramref name="count"/>건을 메모리 큐까지 보낸다. 처리 상한은 없는 호스트에서 쓴다.</summary>
    public static void EnqueueLdap(PortalRig rig, int count)
    {
        var producer = rig.Get<EventProducer>();
        for (var index = 0; index < count; index++)
        {
            producer.Accept(LdapEvents.SearchLine());
        }

        producer.ProcessAvailable();
    }

    /// <summary>RPC 일반 이벤트 <paramref name="count"/>건을 메모리 큐까지 보낸다.</summary>
    public static void EnqueueRpc(PortalRig rig, int count)
    {
        var sink = rig.Get<IRpcConnectionSource>().OpenConnection(1234);
        for (var index = 0; index < count; index++)
        {
            sink.Accept(RpcEvents.CallLine(1234));
        }

        rig.Get<RpcEventProducer>().ProcessAvailable();
    }

    private static async Task DrainWithFailingTransportAsync(PortalRig rig)
    {
        var consumer = rig.Get<EventConsumer>();
        var queue = rig.Get<EventMemoryQueue>();
        using var stop = new CancellationTokenSource();
        var run = consumer.RunAsync(stop.Token);
        PortalRig.WaitUntil(() => consumer.FailedCount == 1 && queue.Count == 0);
        await stop.CancelAsync();
        await run;
    }
}
