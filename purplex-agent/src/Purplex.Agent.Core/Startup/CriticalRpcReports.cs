namespace Purplex.Agent.Core.Startup;

/// <summary>실제 대상에 연결된 RPC 보고만 공용 표시의 안정 시간에 사용한다.</summary>
internal sealed class CriticalRpcReports
{
    private readonly Dictionary<long, bool> _protection = [];
    private readonly HashSet<long> _connections = [];
    private long? _processId;
    private long? _creationTime;
    private bool _reconnecting;

    public bool IsProtected => _processId is { } processId &&
        ((_protection.TryGetValue(processId, out var added) && added) || (_reconnecting && _connections.Contains(processId)));

    public void Bind(int processId, long creationTime)
    {
        if (_processId != processId || _creationTime != creationTime)
        {
            if (_processId is not null)
            {
                _protection.Clear();
                _connections.Clear();
                _reconnecting = false;
            }

            _processId = processId;
            _creationTime = creationTime;
        }
    }

    public void BeginReconnect() => _reconnecting = true;

    public void BeginInjection() => _reconnecting = false;

    public void ReportProtection(long processId, bool added)
    {
        if (_processId == processId || _protection.ContainsKey(processId) || _protection.Count < 1024)
        {
            _protection[processId] = added;
        }

        if (!added)
        {
            _connections.Remove(processId);
            if (_processId == processId)
            {
                _reconnecting = false;
            }
        }
    }

    public void ReportConnection(long processId)
    {
        if (_processId == processId || _connections.Count < 1024)
        {
            _connections.Add(processId);
        }
    }
}
