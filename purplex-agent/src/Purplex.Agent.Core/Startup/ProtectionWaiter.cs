using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Startup;

/// <summary>
/// 주입 뒤의 두 가지 30초 대기를 맡는다(BR-51~53). 새 주입은 protection_added를, 재연결은 파이프 연결을 기다린다.
/// 파이프 읽기 스레드가 알림을 부르므로 상태를 잠금으로 지키고, 기다리는 쪽 깨우기는 잠금 밖에서 한다.
/// </summary>
public sealed class ProtectionWaiter : IProtectionEventSink
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    private readonly object _gate = new();
    private readonly PathServices _services;
    private TaskCompletionSource? _addedWait;
    private TaskCompletionSource? _connectionWait;
    private bool _addedSeen;
    private bool _removedSeen;
    private bool _connected;

    public ProtectionWaiter(PathServices services)
    {
        _services = services;
    }

    /// <summary>보호가 시작됐다는 알림. 크래시 방지 표시의 10분 재기가 이 알림을 따른다.</summary>
    public event EventHandler? ProtectionAdded;

    /// <summary>보호가 해제됐다는 알림. 값은 DLL이 보낸 사유 그대로다.</summary>
    public event EventHandler<string>? ProtectionRemoved;

    public event EventHandler<bool>? ConnectionChanged;

    /// <summary>주입 시도를 시작한다. 이전 DLL의 해제 보고를 이번 시도의 결과로 보지 않게 한다.</summary>
    public void BeginAttempt()
    {
        lock (_gate)
        {
            _removedSeen = false;
        }
    }

    /// <summary>protection_added를 30초 기다린다. 시간이 지나면 사유를 켜고 끝낸다. 취소는 사유 없이 바로 끝낸다.</summary>
    public async Task WaitForProtectionAddedAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource wait;
        lock (_gate)
        {
            // 시도가 성공하자마자 온 보고를 놓치지 않는다. 해제 보고를 놓치면 30초 뒤 시간 초과가 실제 사유를 덮는다.
            if (_addedSeen || _removedSeen)
            {
                return;
            }

            wait = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _addedWait = wait;
        }

        try
        {
            await wait.Task.WaitAsync(WaitLimit, _services.Clock, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _services.SetInjectionReason(InjectionReasons.ReportTimeout);
            _services.Journal?.ReportTimedOut(InjectionReasons.ReportTimeout);
        }
        catch (OperationCanceledException)
        {
            // 서비스가 멈추는 중이다. 사유를 켜지 않는다(BR-59).
        }
        finally
        {
            lock (_gate)
            {
                _addedWait = null;
            }
        }
    }

    /// <summary>파이프 연결을 30초 기다린다. 연결되면 true, 시간이 지나거나 취소되면 false다.</summary>
    public async Task<bool> WaitForConnectionAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource wait;
        lock (_gate)
        {
            if (_connected)
            {
                return true;
            }

            wait = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _connectionWait = wait;
        }

        try
        {
            await wait.Task.WaitAsync(WaitLimit, _services.Clock, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            return false;
        }
        finally
        {
            lock (_gate)
            {
                _connectionWait = null;
            }
        }
    }

    public void OnConnectionChanged(bool connected)
    {
        TaskCompletionSource? wait;
        lock (_gate)
        {
            _connected = connected;
            wait = connected ? _connectionWait : null;
        }

        wait?.TrySetResult();
        ConnectionChanged?.Invoke(this, connected);
    }

    /// <summary>보호 시작 보고. 늦게 와도 사유를 지우고 성공으로 처리한다(BR-51, BR-55).</summary>
    public void OnProtectionAdded()
    {
        TaskCompletionSource? wait;
        lock (_gate)
        {
            _addedSeen = true;
            wait = _addedWait;
        }

        _services.Reasons.Clear(StatusReasonSlot.Injection);
        _services.Journal?.Protected();
        _services.Log.Information("LDAP 보호가 시작되었습니다");
        wait?.TrySetResult();
        ProtectionAdded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>보호 해제 보고. 기다리는 중이면 끝내고 사유를 켠다.</summary>
    public void OnProtectionRemoved(string reason)
    {
        TaskCompletionSource? wait;
        lock (_gate)
        {
            _addedSeen = false;
            _removedSeen = true;
            wait = _addedWait;
        }

        _services.SetInjectionReason(InjectionReasons.Released(reason));
        _services.Journal?.Released(reason);
        wait?.TrySetResult();
        ProtectionRemoved?.Invoke(this, reason);
    }
}
