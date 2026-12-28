using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// Collector로 보내는 작업을 묶어 함께 시작하고 함께 끝낸다. 채널(LDAP·RPC)마다 새 이벤트 작업과 WAL 작업을 따로 두어,
/// 하나가 응답 없는 노드를 기다려도 나머지는 멈추지 않는다(PIPE-001 BR-25).
/// </summary>
public sealed class EventConsumer
{
    private readonly FreshEventSender[] _fresh;
    private readonly WalResender[] _stored;

    /// <summary>WAL 없이 보내기만 한다. 보내지 못한 이벤트는 보관할 곳이 없어 실패로 센다.</summary>
    public EventConsumer(EventMemoryQueue queue, IEventTransport transport, EventConsumerReporting reporting)
        : this(new FreshEventSource(queue, EventOrigin.Ldap, null), new FreshEventSource(queue, EventOrigin.Rpc, null), transport, reporting)
    {
    }

    public EventConsumer(EventConsumerSources sources, IEventTransport transport, EventConsumerReporting reporting)
        : this(
            new FreshEventSource((sources ?? throw new ArgumentNullException(nameof(sources))).Queue, EventOrigin.Ldap, sources.Ldap),
            new FreshEventSource(sources.Queue, EventOrigin.Rpc, sources.Rpc),
            transport,
            reporting)
    {
    }

    private EventConsumer(FreshEventSource ldap, FreshEventSource rpc, IEventTransport transport, EventConsumerReporting reporting)
    {
        var warning = new UnexpectedSendWarning(reporting);
        _fresh = [new FreshEventSender(ldap, transport, warning), new FreshEventSender(rpc, transport, warning)];
        _stored = [.. new[] { ldap.Wal, rpc.Wal }.OfType<EventWal>().Select(wal => new WalResender(wal, transport))];
    }

    /// <summary>메모리 큐 경로에서 "보낼 수 없음"으로 버린 수(BR-7). WAL 쪽 잃은 수는 각 WAL이 센다.</summary>
    public long FailedCount => _fresh.Sum(sender => sender.FailedCount);

    /// <summary>모든 작업이 끝나야 끝난다. 멈춘 뒤 메모리 큐를 WAL로 옮기는 쪽이 보내던 이벤트를 놓치지 않게 하려는 것이다(BR-44).</summary>
    public Task RunAsync(CancellationToken cancellationToken)
    {
        // 전송이 기다림 없이 끝나는 동안에는 작업이 스레드를 내놓지 않으므로 하나씩 따로 띄운다.
        var runs = _fresh.Select(sender => Task.Run(() => sender.RunAsync(cancellationToken), CancellationToken.None))
            .Concat(_stored.Select(sender => Task.Run(() => sender.RunAsync(cancellationToken), CancellationToken.None)));
        return Task.WhenAll(runs);
    }
}
