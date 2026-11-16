namespace Purplex.Agent.Core.Startup;

/// <summary>
/// 크래시 반복을 끊는 디스크 표시의 판단(BR-42~49). 주입 전에 값을 늘려 쓰고, 10분 동안 탈이 없으면 지운다.
/// 파일 읽기·쓰기는 <see cref="ICrashMarkerFile"/>에 맡기고 여기는 값과 시간만 판단한다.
/// </summary>
public sealed class CrashMarkerKeeper
{
    private const int SkipThreshold = 3;
    private static readonly TimeSpan StableTime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DeleteRetry = TimeSpan.FromSeconds(60);

    private readonly object _gate = new();
    private readonly ICrashMarkerFile _file;
    private readonly PathServices _services;
    private int _valueBefore;
    private DateTimeOffset? _stableSince;
    private DateTimeOffset? _nextDeleteAt;
    private bool _deleteWarned;
    private bool _done;
    private bool _stabilityBlocked;

    public CrashMarkerKeeper(ICrashMarkerFile file, PathServices services)
    {
        _file = file;
        _services = services;
    }

    /// <summary>protection_added를 받았다. 재는 중이 아니면 지금부터 10분을 잰다(BR-46).</summary>
    public void OnProtectionAdded()
    {
        lock (_gate)
        {
            if (!_done && !_stabilityBlocked && _stableSince is null)
            {
                _stableSince = _services.Clock.GetUtcNow();
            }
        }
    }

    /// <summary>protection_removed를 받았다. 재기를 멈춘다. 다시 added를 받으면 처음부터 잰다.</summary>
    public void OnProtectionRemoved()
    {
        lock (_gate)
        {
            _stableSince = null;
        }
    }

    /// <summary>재연결 경로에 들어갔다. 표시가 있으면 지금부터 10분 뒤에 지운다. 값은 늘리지 않는다(BR-49).</summary>
    public void BeginReconnect()
    {
        var state = ReadCurrent(allowAnyOwner: true);
        if (state.Failure is not null)
        {
            lock (_gate)
            {
                _stabilityBlocked = true;
                _stableSince = null;
            }

            _services.Log.Warning($"크래시 방지 표시 파일이 손상되어 지우지 않습니다 ({_file.Path})");
            return;
        }

        lock (_gate)
        {
            _stabilityBlocked = false;
        }

        if (state.Value > 0)
        {
            lock (_gate)
            {
                _stableSince ??= _services.Clock.GetUtcNow();
            }
        }
    }

    /// <summary>주기 처리가 부른다. 10분이 지났으면 표시를 지우고, 실패하면 60초마다 다시 지운다(BR-47).</summary>
    public void Tick()
    {
        var now = _services.Clock.GetUtcNow();
        lock (_gate)
        {
            var due = _stableSince is { } since && now - since >= StableTime;
            if (_done || !due || now < _nextDeleteAt)
            {
                return;
            }
        }

        try
        {
            _file.Delete();
        }
        catch (IOException exception)
        {
            lock (_gate)
            {
                _nextDeleteAt = now + DeleteRetry;
            }

            WarnDeleteFailure(exception);
            return;
        }

        lock (_gate)
        {
            _done = true;
            _stableSince = null;
        }
    }

    /// <summary>새 주입 전에 표시를 보고 값을 늘려 쓴다. 주입해도 되면 null, 아니면 주입 자리에 켤 원인 문구를 돌려준다.</summary>
    internal string? BeginInjection()
    {
        var state = ReadCurrent(allowAnyOwner: false);
        if (state.Failure is not null)
        {
            return state.Failure;
        }

        try
        {
            _file.Write(CrashMarkerFormat.Serialize(state.Value + 1, _services.Clock.GetUtcNow()));
        }
        catch (IOException exception)
        {
            return InjectionReasons.MarkerWriteFailed(exception.Message);
        }

        lock (_gate)
        {
            _valueBefore = state.Value;
            _done = false;
            _stabilityBlocked = false;
            _stableSince = null;
            _nextDeleteAt = null;
        }

        return null;
    }

    /// <summary>앞선 안정 시간 확인 뒤 늦게 참여하는 보호에도 새 표시를 남긴다.</summary>
    internal (bool Reopened, string? Failure) ReopenIfStable()
    {
        lock (_gate)
        {
            return _done ? (true, BeginInjection()) : (false, null);
        }
    }

    /// <summary>3번의 시도가 모두 확실히 실패했을 때 표시를 시작 전 값으로 되돌린다(BR-48). 실패하면 BR-47의 경고만 남긴다.</summary>
    internal void RevertToBefore()
    {
        int before;
        lock (_gate)
        {
            before = _valueBefore;
        }

        try
        {
            if (before == 0)
            {
                _file.Delete();
            }
            else
            {
                _file.Write(CrashMarkerFormat.Serialize(before, _services.Clock.GetUtcNow()));
            }
        }
        catch (IOException exception)
        {
            WarnDeleteFailure(exception);
        }
    }

    private void WarnDeleteFailure(IOException exception)
    {
        lock (_gate)
        {
            if (_deleteWarned)
            {
                return;
            }

            _deleteWarned = true;
        }

        _services.Log.Warning($"크래시 방지 표시 파일을 지우지 못했습니다: {exception.Message}");
    }

    /// <summary>
    /// 표시 파일을 읽어 연속 시작 수를 정한다. 없거나 소유자가 다르면 0이고, 주입을 막아야 하는 상태면 Failure에 원인 문구가 있다.
    /// 재연결 경로는 값이 아니라 파일이 있는지만 보므로 소유자와 연속 시작 상한을 따지지 않는다.
    /// </summary>
    private MarkerState ReadCurrent(bool allowAnyOwner)
    {
        MarkerFileRead read;
        try
        {
            read = _file.Read();
        }
        catch (IOException)
        {
            return MarkerState.Blocked(InjectionReasons.MarkerCorrupt(_file.Path));
        }

        if (read.Bytes is null)
        {
            return MarkerState.Of(0);
        }

        if (!read.OwnerAllowed && !allowAnyOwner)
        {
            _services.Log.Warning($"크래시 방지 표시 파일의 소유자가 허용되지 않아 무시합니다 ({_file.Path})");
            return MarkerState.Of(0);
        }

        var content = CrashMarkerFormat.Parse(read.Bytes);
        if (content.IsCorrupt)
        {
            return MarkerState.Blocked(InjectionReasons.MarkerCorrupt(_file.Path));
        }

        return !allowAnyOwner && content.ConsecutiveStarts >= SkipThreshold
            ? MarkerState.Blocked(InjectionReasons.CrashLoop(content.ConsecutiveStarts, _file.Path))
            : MarkerState.Of(content.ConsecutiveStarts);
    }

    private sealed record MarkerState(int Value, string? Failure)
    {
        public static MarkerState Of(int value) => new(value, null);

        public static MarkerState Blocked(string failure) => new(0, failure);
    }
}
