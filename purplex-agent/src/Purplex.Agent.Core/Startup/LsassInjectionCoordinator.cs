namespace Purplex.Agent.Core.Startup;

/// <summary>두 보호가 같은 중요 프로세스의 표시와 주입 구간을 함께 사용하게 한다.</summary>
public sealed class LsassInjectionCoordinator : IDisposable
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _serial = new(1, 1);
    private readonly CrashMarkerKeeper _marker;
    private readonly HashSet<string> _participants;
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private readonly SharedRiskAttempts _attempts = new();
    private readonly CriticalRpcReports _rpcReports = new();
    private bool _marked;
    private bool _reverted;
    private bool _disposeRequested;
    private int _leases;
    private int _waiting;
    private string? _blockedReason;
    private bool _ldapReconnecting;

    public LsassInjectionCoordinator(CrashMarkerKeeper marker, IEnumerable<string> participants)
    {
        _marker = marker;
        _participants = new HashSet<string>(participants, StringComparer.Ordinal);
    }

    public async Task<LsassInjectionLease> EnterAsync(string participant, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposeRequested, this);
            _waiting++;
        }

        try
        {
            await _serial.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lock (_gate)
            {
                _waiting--;
                DisposeIfIdle();
            }

            throw;
        }

        lock (_gate)
        {
            _waiting--;
            _leases++;
            if (_participants.Add(participant))
            {
                _marker.OnProtectionRemoved();
            }
            if (_reverted)
            {
                _marked = false;
                _reverted = false;
            }

            if (participant == "rpc")
            {
                _rpcReports.BeginInjection();
                SyncRpcProtection();
            }
            else if (participant == "ldap")
            {
                _ldapReconnecting = false;
            }

            if (!_marked && _blockedReason is null)
            {
                _attempts.BeginWindow();
                _blockedReason = _marker.BeginInjection();
                _marked = _blockedReason is null;
            }
            else if (_marked && _blockedReason is null)
            {
                var reopened = _marker.ReopenIfStable();
                _blockedReason = reopened.Failure;
                if (reopened.Reopened)
                {
                    _attempts.BeginWindow();
                }
            }
            if (_blockedReason is null)
            {
                _attempts.Begin(participant);
            }

            RefreshStability();

            return new LsassInjectionLease(this, participant, _blockedReason);
        }
    }

    public void Skip(string participant)
    {
        lock (_gate)
        {
            _participants.Remove(participant);
            RefreshStability();
            RevertIfCertain();
        }
    }

    public void Reconnect(string participant)
    {
        lock (_gate)
        {
            _participants.Add(participant);
            _attempts.Reconnect(participant);
            if (participant == "rpc")
            {
                _rpcReports.BeginReconnect();
                SyncRpcProtection();
            }
            else if (participant == "ldap")
            {
                _ldapReconnecting = true;
            }
            _marker.BeginReconnect();
            RefreshStability();
            RevertIfCertain();
        }
    }

    public void ProtectionAdded(string participant)
    {
        lock (_gate)
        {
            _reported.Add(participant);
            RefreshStability();
        }
    }

    public void BindCriticalProcess(int processId, long creationTime)
    {
        lock (_gate)
        {
            _rpcReports.Bind(processId, creationTime);
            SyncRpcProtection();
        }
    }

    /// <summary>파이프에서 확인한 PID만 받아 실제 대상이 정해진 뒤에 보고를 사용한다.</summary>
    public void ReportRpcProtection(long processId, bool added)
    {
        lock (_gate)
        {
            _rpcReports.ReportProtection(processId, added);
            SyncRpcProtection();
        }
    }

    public void ReportRpcConnection(long processId)
    {
        lock (_gate)
        {
            _rpcReports.ReportConnection(processId);
            SyncRpcProtection();
        }
    }

    public void ReportLdapConnection()
    {
        lock (_gate)
        {
            if (_ldapReconnecting)
            {
                _reported.Add("ldap");
                RefreshStability();
            }
        }
    }

    private void SyncRpcProtection()
    {
        if (_rpcReports.IsProtected)
        {
            _reported.Add("rpc");
        }
        else
        {
            _reported.Remove("rpc");
        }

        RefreshStability();
    }

    public void ProtectionRemoved(string participant)
    {
        lock (_gate)
        {
            _reported.Remove(participant);
            _marker.OnProtectionRemoved();
        }
    }

    public void Tick()
    {
        lock (_gate)
        {
            _marker.Tick();
        }
    }

    internal void Complete(string participant, bool certainFailure)
    {
        lock (_gate)
        {
            _attempts.Complete(participant, certainFailure);
            RevertIfCertain();
        }
    }

    internal void Release()
    {
        lock (_gate)
        {
            _leases--;
            _serial.Release();
            DisposeIfIdle();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposeRequested = true;
            DisposeIfIdle();
        }
    }

    private void RefreshStability()
    {
        if (_participants.Count > 0 && _participants.All(_reported.Contains))
        {
            _marker.OnProtectionAdded();
        }
        else
        {
            _marker.OnProtectionRemoved();
        }
    }

    private void RevertIfCertain()
    {
        if (_marked && !_reverted && _attempts.CanRevert(_participants))
        {
            _marker.RevertToBefore();
            _reverted = true;
        }
    }

    private void DisposeIfIdle()
    {
        if (_disposeRequested && _leases == 0 && _waiting == 0)
        {
            _serial.Dispose();
        }
    }
}
