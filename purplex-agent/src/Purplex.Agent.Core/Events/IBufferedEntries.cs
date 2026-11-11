namespace Purplex.Agent.Core.Events;

/// <summary>버퍼에 쌓인 이벤트를 꺼내는 입구. 관리 이벤트와 일반 이벤트가 따로 쌓인다.</summary>
public interface IBufferedEntries<TEntry>
    where TEntry : class
{
    bool TryTakeManagement(out TEntry? entry);

    bool TryTakeGeneral(out TEntry? entry);
}
