namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// 내장 필터 파일 처리를 하나씩 돌린다. 시작 처리와 변경 처리가 같은 잠금을 쓰고(BR-26),
/// 변경 알림은 마지막 알림 뒤 500ms가 지나야 한 번 처리한다(BR-24). 알림은 처리 중에도 바로 돌아온다.
/// </summary>
public sealed class PlatformFilterChangeProcessor
{
    public static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(500);

    private readonly object _processing = new();
    private readonly object _notice = new();
    private readonly PlatformFilterDocumentLoader _loader;
    private readonly PlatformFilterApplier _applier;
    private readonly TimeProvider _clock;
    private readonly PlatformFileBaseline _baseline = new();
    private DateTimeOffset? _lastNotified;
    private int _active;

    public PlatformFilterChangeProcessor(PlatformFilterDocumentLoader loader, PlatformFilterApplier applier, TimeProvider clock)
    {
        _loader = loader;
        _applier = applier;
        _clock = clock;
    }

    /// <summary>알림을 가져간 순간부터 그 처리가 끝날 때까지, 그리고 시작 처리 중에 참이다.</summary>
    public bool IsProcessing => Volatile.Read(ref _active) > 0;

    /// <summary>파일이 바뀌었다는 알림. 처리 중에도 막지 않는다.</summary>
    public void NotifyChanged()
    {
        lock (_notice)
        {
            _lastNotified = _clock.GetUtcNow();
        }
    }

    /// <summary>마지막 알림 뒤 500ms가 지났으면 한 번 처리한다.</summary>
    public void Poll()
    {
        lock (_notice)
        {
            if (_lastNotified is not { } notified || _clock.GetUtcNow() - notified < QuietPeriod)
            {
                return;
            }

            _lastNotified = null;
            Interlocked.Increment(ref _active);
        }

        try
        {
            lock (_processing)
            {
                Process(startup: false);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _active);
        }
    }

    /// <summary>서비스 시작 때 한 번 처리한다. 같은 파일이 이미 적용돼 있어도 다시 적용한다(BR-23).</summary>
    public void ProcessStartup()
    {
        Interlocked.Increment(ref _active);
        try
        {
            lock (_processing)
            {
                Process(startup: true);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _active);
        }
    }

    /// <summary><c>Ldap</c> 보호 모드: 우리 필터를 지운다(BR-30). 파일은 읽지 않는다.</summary>
    public void ClearForLdapMode()
    {
        lock (_processing)
        {
            _applier.ClearOwnFilters("보호 모드 Ldap");
        }
    }

    private void Process(bool startup)
    {
        var load = _loader.Load();
        switch (load.State)
        {
            case PlatformFileState.Missing:
                ProcessMissing(startup);
                break;
            case PlatformFileState.Unreadable:
            case PlatformFileState.Invalid:
                _applier.Reject(load);
                break;
            default:
                ProcessLoaded(load, startup);
                break;
        }
    }

    private void ProcessMissing(bool startup)
    {
        if (!startup && _baseline.MatchesMissing)
        {
            return;
        }

        if (_applier.ClearOwnFilters("파일 없음"))
        {
            _baseline.RecordMissing();
        }
    }

    private void ProcessLoaded(PlatformFileLoad load, bool startup)
    {
        if (!startup && _baseline.Matches(load.FileBytes.Span))
        {
            return;
        }

        var set = CanonicalRuleReader.Read(load.CanonicalBytes);
        if (!set.Readable)
        {
            _applier.RejectDocument(set.ErrorLocation!);
            return;
        }

        var succeeded = set.Rules.Count == 0 ? _applier.ClearOwnFilters("규칙 없음") : _applier.Apply(set.Rules, load.Hash);
        if (succeeded)
        {
            _baseline.RecordBytes(load.FileBytes);
        }
    }
}
