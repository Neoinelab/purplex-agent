namespace Purplex.Agent.Core.Events;

/// <summary>파이프 줄을 읽어 일반 이벤트는 수신 버퍼로, 관리 이벤트는 관리 버퍼로 나눈다(BR-84).</summary>
public sealed class EventIntake : IBufferedEntries<LdapEventEntry>
{
    private readonly LdapEventLineReader _reader;
    private readonly ReceiveBuffer _general;
    private readonly ManagementBuffer _management;

    public EventIntake(LdapEventLineReader reader, ReceiveBuffer general, ManagementBuffer management)
    {
        _reader = reader;
        _general = general;
        _management = management;
    }

    public void Accept(ReadOnlySpan<byte> line)
    {
        if (!_reader.TryRead(line, out var entry) || entry is null)
        {
            return;
        }

        if (EventOperations.IsManagement(entry.Operation))
        {
            _management.TryAdd(entry);
        }
        else
        {
            _general.TryAdd(entry);
        }
    }

    public bool TryTakeManagement(out LdapEventEntry? entry) => _management.TryTake(out entry);

    public bool TryTakeGeneral(out LdapEventEntry? entry) => _general.TryTake(out entry);
}
