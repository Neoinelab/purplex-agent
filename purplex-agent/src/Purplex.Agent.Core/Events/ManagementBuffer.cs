using System.Globalization;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>관리 이벤트 전용 버퍼(BR-84). 일반 이벤트가 가득 차도 적용 보고가 버려지지 않게 따로 둔다. 넘치면 오류 로그를 남긴다.</summary>
public sealed class ManagementBuffer
{
    private readonly ReceiveBuffer _inner;
    private readonly int _capacity;
    private readonly IAgentLog _log;

    public ManagementBuffer(int capacity, IAgentLog log)
    {
        _inner = new ReceiveBuffer(capacity);
        _capacity = capacity;
        _log = log;
    }

    public int Count => _inner.Count;

    public long DroppedCount => _inner.DroppedCount;

    public bool QueueFull => _inner.QueueFull;

    public bool TryAdd(LdapEventEntry entry)
    {
        var added = _inner.TryAdd(entry);
        if (!added)
        {
            _log.Error($"관리 이벤트 버퍼가 가득 차 새 이벤트를 버렸습니다 (상한 {_capacity.ToString(CultureInfo.InvariantCulture)}개)");
        }

        return added;
    }

    public bool TryTake(out LdapEventEntry? entry) => _inner.TryTake(out entry);
}
