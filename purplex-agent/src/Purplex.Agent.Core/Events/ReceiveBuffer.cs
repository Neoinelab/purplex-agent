namespace Purplex.Agent.Core.Events;

/// <summary>LDAP 이벤트용 수신 버퍼(BR-80). 가득 참 규칙은 RPC와 같은 <see cref="BoundedEventBuffer{TEntry}"/>가 가진다.</summary>
public sealed class ReceiveBuffer
{
    private readonly BoundedEventBuffer<LdapEventEntry> _inner;

    public ReceiveBuffer(int capacity)
    {
        _inner = new BoundedEventBuffer<LdapEventEntry>(capacity);
    }

    public int Count => _inner.Count;

    public long DroppedCount => _inner.DroppedCount;

    public bool QueueFull => _inner.QueueFull;

    public bool TryAdd(LdapEventEntry entry) => _inner.TryAdd(entry);

    public bool TryTake(out LdapEventEntry? entry) => _inner.TryTake(out entry);
}
