using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Service.Runtime;

/// <summary>LDAP 적용 결과를 기다리는 쪽이 받는 일. 적용 결과이거나 DLL 연결이 끊긴 일이다.</summary>
public sealed record ApplyRelayEvent(ApplyOutcome? Outcome, string RejectReason)
{
    public bool IsDisconnect => Outcome is null;
}

/// <summary>
/// 적용 추적기가 정한 결과(확인·거부·시간 초과·불일치)와 DLL 연결 변화를 배포 처리가 기다릴 수 있게 전한다(PORTAL-002 BR-12·BR-13).
/// 결과는 보고 처리와 시간 확인이 낸다. 기다리는 쪽은 문서를 내보내기 전에 <see cref="Mark"/>로 자리를 잡아 그 뒤의 일만 받는다.
/// </summary>
public sealed class ApplyOutcomeRelay
{
    private const int KeptEvents = 64;

    private readonly object _gate = new();
    private readonly List<(long Index, ApplyRelayEvent Event)> _events = [];
    private TaskCompletionSource _signal = NewSignal();
    private long _count;
    private bool _connected;

    /// <summary>LDAP DLL이 이벤트 파이프에 연결돼 있는지.</summary>
    public bool Connected
    {
        get
        {
            lock (_gate)
            {
                return _connected;
            }
        }
    }

    public long Mark()
    {
        lock (_gate)
        {
            return _count;
        }
    }

    public void ConnectionChanged(bool connected)
    {
        lock (_gate)
        {
            _connected = connected;
            if (!connected)
            {
                Add(new ApplyRelayEvent(null, string.Empty));
            }
        }
    }

    /// <summary>보고나 시간 확인의 결과를 받는다. 결과가 없었던 처리(None)와 늦은 확인 다시 쓰기는 기다리는 쪽에 의미가 없어 버린다.</summary>
    public void Observed(LdapEventEntry? entry, ApplyOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Result is ApplyResult.None or ApplyResult.LateConfirmationRewritten)
        {
            return;
        }

        lock (_gate)
        {
            Add(new ApplyRelayEvent(outcome, entry?.Reason ?? string.Empty));
        }
    }

    /// <summary><paramref name="mark"/> 뒤에 처음 생긴 일을 돌려준다. 서비스가 멈추면 취소 예외가 난다.</summary>
    public async Task<ApplyRelayEvent> WaitAsync(long mark, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task pending;
            lock (_gate)
            {
                foreach (var (index, found) in _events)
                {
                    if (index >= mark)
                    {
                        return found;
                    }
                }

                pending = _signal.Task;
            }

            await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private void Add(ApplyRelayEvent relayEvent)
    {
        _events.Add((_count++, relayEvent));
        if (_events.Count > KeptEvents)
        {
            _events.RemoveAt(0);
        }

        var signal = _signal;
        _signal = NewSignal();
        signal.TrySetResult();
    }
}
