namespace Purplex.Agent.Core.Wal;

/// <summary>다시 보내기를 쉬는 일과 그 경고(BR-27·BR-80). 쉬는 동안에도 메모리 큐와 다른 채널의 WAL은 보낸다.</summary>
public sealed partial class EventWal
{
    private static readonly TimeSpan WarningInterval = TimeSpan.FromSeconds(60);

    private bool _resting;
    private ITimer? _restTimer;
    private DateTimeOffset? _lastResendWarning;
    private DateTimeOffset? _lastReadWarning;

    private bool IsResting
    {
        get
        {
            lock (_gate)
            {
                return _resting;
            }
        }
    }

    /// <summary>전송 창구의 예상하지 못한 예외(BR-27). 쉬고, L519는 60초에 한 줄이다.</summary>
    public void Fail(WalItem item, Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        bool warn;
        lock (_gate)
        {
            if (!ReferenceEquals(item, _current))
            {
                return;
            }

            ReturnDirectLocked();
            StartRestLocked();
            warn = TakeWarningTurnLocked(ref _lastResendWarning);
        }

        if (warn)
        {
            _ports.Log.Warning(WalLogText.ResendFailed(error));
        }
    }

    // 열거나 읽지 못한 것은 잃음이 아니다. 위치·수·파일을 그대로 두고 쉰 뒤 같은 위치부터 새로 연다(BR-80).
    // 잃음으로 세고 넘어가면 진행 위치가 그 세그먼트 뒤로 가 다음 시작이 파일을 지운다.
    private void RestAfterReadFailure(WalSegment segment, Exception error)
    {
        bool warn;
        lock (_gate)
        {
            segment.Reader?.Dispose();
            segment.Reader = null;
            StartRestLocked();
            warn = TakeWarningTurnLocked(ref _lastReadWarning);
        }

        if (warn)
        {
            _ports.Log.Warning(WalLogText.ReadFailed(_options.Channel, segment.Name, error));
        }
    }

    // 같은 경고는 60초에 한 줄까지 남긴다(BR-27·BR-80).
    private bool TakeWarningTurnLocked(ref DateTimeOffset? last)
    {
        var now = _ports.Clock.GetUtcNow();
        if (last is { } previous && now - previous < WarningInterval)
        {
            return false;
        }

        last = now;
        return true;
    }

    private void StartRestLocked()
    {
        _resting = true;
        _restTimer?.Dispose();
        _restTimer = _ports.Clock.CreateTimer(_ => EndRest(), null, TimeSpan.FromMilliseconds(_options.ConsumerRetryMs), Timeout.InfiniteTimeSpan);
    }

    private void EndRest()
    {
        lock (_gate)
        {
            _resting = false;
            _restTimer?.Dispose();
            _restTimer = null;
            SignalReadableLocked();
        }
    }
}
