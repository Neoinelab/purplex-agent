using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>재연결 대기 하나. 정해진 시간만큼 지나면 <see cref="Waiting"/>이 끝나고, 버리면 타이머를 거둔다.</summary>
public sealed class PortalRetryWait : IDisposable
{
    private readonly TimeProvider _clock;
    private readonly CancellationToken _stop;
    private CancellationTokenSource _cancel;
    private int _disposed;

    public PortalRetryWait(TimeSpan delay, TimeProvider clock, CancellationToken stop)
    {
        Delay = delay;
        _clock = clock;
        _stop = stop;
        _cancel = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Waiting = Task.Delay(delay, clock, _cancel.Token);
    }

    public TimeSpan Delay { get; }

    public Task Waiting { get; private set; }

    /// <summary>지금부터 같은 시간을 다시 센다. 시도가 오래 걸려 시간 초과로 끝난 뒤에 쓴다(BR-24).</summary>
    public void Restart()
    {
        _cancel.Cancel();
        _cancel.Dispose();
        _cancel = CancellationTokenSource.CreateLinkedTokenSource(_stop);
        Waiting = Task.Delay(Delay, _clock, _cancel.Token);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _cancel.Cancel();
            _cancel.Dispose();
        }
    }
}

/// <summary>재연결 대기를 정한다. 계산은 Core의 <see cref="ReconnectBackoff"/>이고 난수와 시계만 여기서 넣는다(BR-21).</summary>
public sealed class PortalRetryPolicy
{
    private readonly ReconnectBackoff _backoff;
    private readonly IPortalRandom _random;
    private readonly TimeProvider _clock;
    private int _consecutiveFailures;

    public PortalRetryPolicy(ReconnectBackoff backoff, IPortalRandom random, TimeProvider clock)
    {
        _backoff = backoff;
        _random = random;
        _clock = clock;
    }

    /// <summary>
    /// 연결을 시도하기 전에 부른다. 실패 뒤 기다릴 시간을 미리 정해 타이머를 켜 둔다. 시도가 실패한 순간부터
    /// 타이머를 만들면 그 사이에 시계가 움직여 대기가 한 박자 밀릴 수 있다. 성공하면 기준 대기를 되돌리므로 미리 늘려 둬도 된다.
    /// </summary>
    public PortalRetryWait ArmBeforeAttempt(CancellationToken stop) => new(_backoff.AfterFailure(_random.Next()), _clock, stop);

    /// <summary>연결이 끊긴 순간에 부른다. 기준 대기는 늘리지 않는다.</summary>
    public PortalRetryWait ArmAfterDisconnect(CancellationToken stop) => new(_backoff.AfterDisconnect(_random.Next()), _clock, stop);

    public int NoteFailure() => ++_consecutiveFailures;

    public void Connected()
    {
        _consecutiveFailures = 0;
        _backoff.MarkConnected();
    }
}
