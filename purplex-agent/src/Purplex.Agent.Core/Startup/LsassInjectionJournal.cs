namespace Purplex.Agent.Core.Startup;

/// <summary>
/// 시작 경로와 보고 대기가 LSASS 주입 상황을 적고, 조회가 그 순간의 값을 읽는다(PORTAL-004 BR-25·BR-28).
/// 여러 스레드(시작 경로, 파이프 처리, 조회)가 부르므로 잠금으로 지킨다. 메모리에만 둔다.
/// </summary>
public sealed class LsassInjectionJournal
{
    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private LsassInjectionSnapshot _latest = new();

    public LsassInjectionJournal(TimeProvider clock)
    {
        _clock = clock;
    }

    public LsassInjectionSnapshot Latest
    {
        get
        {
            lock (_gate)
            {
                return _latest;
            }
        }
    }

    /// <summary>주입 대상이나 이미 DLL이 있는 LSASS의 PID.</summary>
    public void Target(int processId)
    {
        lock (_gate)
        {
            _latest = _latest with { ProcessId = processId };
        }
    }

    /// <summary>주입하지 않기로 했다. 시작 경로 밖의 안전 잠금 거절도 여기에 적는다.</summary>
    public void Skip(string cause) => Move(LsassInjectionPhase.Skipped, cause);

    /// <summary>주입 시도 하나를 시작한다. 상황의 시작 시각은 첫 시도 때다.</summary>
    public void AttemptStarted()
    {
        lock (_gate)
        {
            var since = _latest.Phase == LsassInjectionPhase.Injecting ? _latest.Since : _clock.GetUtcNow();
            _latest = _latest with { Phase = LsassInjectionPhase.Injecting, Cause = string.Empty, Attempts = _latest.Attempts + 1, Since = since };
        }
    }

    /// <summary>시작 경로가 예외로 끝났다. 그때까지의 단계와 시도 수는 그대로 둔다.</summary>
    public void StartPathFailed(string detail)
    {
        lock (_gate)
        {
            _latest = _latest with { StartFailure = new LsassStartFailure(detail, _clock.GetUtcNow()) };
        }
    }

    public void Fail(string cause) => Move(LsassInjectionPhase.Failed, cause);

    public void ReportTimedOut(string cause) => Move(LsassInjectionPhase.ReportTimedOut, cause);

    public void Released(string reason) => Move(LsassInjectionPhase.Released, reason);

    /// <summary>protection_added를 받았다. 늦게 와도 앞선 상황을 푼다.</summary>
    public void Protected() => Move(LsassInjectionPhase.None, string.Empty);

    private void Move(LsassInjectionPhase phase, string cause)
    {
        lock (_gate)
        {
            _latest = _latest with { Phase = phase, Cause = cause, Since = _clock.GetUtcNow() };
        }
    }
}
