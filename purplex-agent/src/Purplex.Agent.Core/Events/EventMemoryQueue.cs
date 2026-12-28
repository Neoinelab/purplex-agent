using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 처리를 마친 이벤트의 메모리 큐(BR-87). LDAP과 RPC의 자리를 따로 두어, 한 채널이 몰려도 다른 채널의 자리가 줄지 않는다(PIPE-001 BR-6).
/// 가득 차면 새로 들어온 이벤트를 <see cref="Overflow"/>로 넘기고, 넘길 곳이 없으면 버린다.
/// 먼저 받은 이벤트는 밀어내지 않고, 넣는 쪽은 기다리지 않는다.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "LDAP-001 테스트 계약이 정한 이름이다. 컬렉션 인터페이스는 구현하지 않는다.")]
public sealed class EventMemoryQueue
{
    private readonly EventQueueLane _ldap;
    private readonly EventQueueLane _rpc;
    private long _droppedCount;

    /// <param name="capacity">채널 하나의 크기.</param>
    public EventMemoryQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _ldap = new EventQueueLane(capacity);
        _rpc = new EventQueueLane(capacity);
    }

    /// <summary>가득 찼을 때 새 이벤트를 받을 곳(채널별 WAL). 받은 쪽이 못 담은 수를 스스로 세므로 여기서는 세지 않는다.</summary>
    public Action<NormalizedEvent>? Overflow { get; init; }

    /// <summary>두 채널의 합.</summary>
    public int Count => _ldap.Count + _rpc.Count;

    public long DroppedCount => Interlocked.Read(ref _droppedCount);

    public int CountFor(EventOrigin channel) => LaneOf(channel).Count;

    public void Enqueue(NormalizedEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (LaneOf(item.Origin).TryAdd(item))
        {
            return;
        }

        if (Overflow is null)
        {
            Interlocked.Increment(ref _droppedCount);
            return;
        }

        Overflow(item);
    }

    /// <summary>꺼냈지만 보내지도 보관하지도 못한 이벤트를 그 채널의 맨 앞에 되돌린다. 그사이 큐가 찼어도 하나를 더 담는다.</summary>
    public void ReturnToFront(NormalizedEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        LaneOf(item.Origin).ReturnToFront(item);
    }

    public bool TryDequeue(EventOrigin channel, [NotNullWhen(true)] out NormalizedEvent? item) => LaneOf(channel).TryTake(out item);

    /// <summary>채널을 가리지 않고 꺼낸다. 보내기 작업이 멈춘 뒤 나머지를 모두 옮길 때 쓴다.</summary>
    public bool TryDequeue([NotNullWhen(true)] out NormalizedEvent? item) => _ldap.TryTake(out item) || _rpc.TryTake(out item);

    /// <summary>LDAP, RPC 차례로 늘어놓은 사본.</summary>
    public IReadOnlyList<NormalizedEvent> Snapshot() => [.. _ldap.Snapshot(), .. _rpc.Snapshot()];

    /// <summary>그 채널에 이벤트가 생길 때까지 기다린다. 이미 있으면 바로 끝난다.</summary>
    public Task WaitForItemAsync(EventOrigin channel, CancellationToken cancellationToken) => LaneOf(channel).WaitForItemAsync(cancellationToken);

    private EventQueueLane LaneOf(EventOrigin channel) => channel == EventOrigin.Rpc ? _rpc : _ldap;
}
