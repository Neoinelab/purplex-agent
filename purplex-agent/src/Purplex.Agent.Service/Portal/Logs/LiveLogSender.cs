using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Service.Portal.Logs;

/// <summary>실시간 전송을 시작할 때 필요한 값: 어느 세션에, 어디부터, 서비스 멈춤 신호.</summary>
public sealed record LiveStart
{
    public required PortalSession Session { get; init; }

    public required LiveLogTail Tail { get; init; }

    public CancellationToken ServiceStop { get; init; }
}

/// <summary>
/// 실시간 로그 전송을 하나만 돌린다(PORTAL-003 BR-24~BR-29). 2초마다 새 줄을 찾아 log_runtime_appended로 보낸다.
/// 새 요청이 성공하거나, 멈추라는 요청이 오거나, 포털 연결이 끊기거나, 서비스가 멈추면 멈추고 L306을 한 번 남긴다.
/// </summary>
public sealed class LiveLogSender
{
    private const string MessageType = "log_runtime_appended";

    private readonly ILogFolderReader _folder;
    private readonly PortalReplies _replies;
    private readonly TimeProvider _clock;
    private readonly object _gate = new();
    private LiveRun? _current;

    public LiveLogSender(ILogFolderReader folder, PortalReplies replies, TimeProvider clock)
    {
        _folder = folder;
        _replies = replies;
        _clock = clock;
        replies.SessionEnded += OnSessionEnded;
    }

    /// <summary>돌고 있던 전송을 멈추고(원인 로그) 새 전송을 시작한다. 타이머는 시작 로그(L305)보다 먼저 만든다.</summary>
    public void Replace(LiveStart start, string replacedCause)
    {
        var run = new LiveRun(this, start);
        LiveRun? previous;
        lock (_gate)
        {
            previous = _current;
            _current = run;
        }

        previous?.Stop(replacedCause);
        _ = run.RunAsync();
    }

    // 끊김 원인 로그는 재연결 대기가 시작된 뒤에 남긴다. 로그를 보고 시계를 움직이는 쪽의 대기가 그 시각부터 세어진다.
    private void OnSessionEnded(PortalSession session)
    {
        LiveRun? run;
        lock (_gate)
        {
            run = _current?.Session == session ? _current : null;
            _current = run is null ? _current : null;
        }

        run?.Stop("포털 연결 끊김");
    }

    public void StopCurrent(string cause)
    {
        LiveRun? previous;
        lock (_gate)
        {
            previous = _current;
            _current = null;
        }

        previous?.Stop(cause);
    }

    private sealed class LiveRun : IDisposable
    {
        private readonly LiveLogSender _owner;
        private readonly LiveStart _start;
        private readonly CancellationTokenSource _cancel = new();
        private readonly PeriodicTimer _timer;
        private readonly List<CancellationTokenRegistration> _registrations = [];
        private int _stopped;

        public LiveRun(LiveLogSender owner, LiveStart start)
        {
            _owner = owner;
            _start = start;
            _timer = new PeriodicTimer(TimeSpan.FromSeconds(2), owner._clock);
            _registrations.Add(start.ServiceStop.Register(() => Stop("서비스 멈춤")));
            _registrations.Add(start.Session.LostToken.Register(Cancel));
        }

        public void Stop(string cause)
        {
            if (Interlocked.Exchange(ref _stopped, 1) == 0)
            {
                _owner._replies.Log.Info(PortalLogMessages.LiveStopped(cause));
                Cancel();
            }
        }

        public PortalSession Session => _start.Session;

        private void Cancel()
        {
            try
            {
                _cancel.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // 이미 끝난 전송이다.
            }
        }

        public async Task RunAsync()
        {
            try
            {
                while (await _timer.WaitForNextTickAsync(_cancel.Token).ConfigureAwait(false))
                {
                    await TickAsync().ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // 멈춤 요청이다. 원인 로그는 Stop이 이미 남겼다.
            }
            catch (Exception failure)
            {
                // 배경 작업이라 예외가 사라지지 않게 남기고 이 전송을 멈춘다. 포털이 log_runtime을 다시 보내면 새로 시작한다.
                _owner._replies.Log.Warn(PortalLogMessages.LiveReadFailed(failure));
                Stop("오류");
            }
            finally
            {
                foreach (var registration in _registrations)
                {
                    registration.Dispose();
                }

                Dispose();
            }
        }

        public void Dispose()
        {
            _timer.Dispose();
            _cancel.Dispose();
        }

        private async Task TickAsync()
        {
            IReadOnlyList<string> lines;
            try
            {
                lines = _start.Tail.Poll(_owner._folder);
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
                // 이번 차례만 건너뛴다. 읽기 오류는 디버그로만 남긴다(BR-27).
                _owner._replies.Log.Debug(PortalLogMessages.LiveReadFailed(failure));
                return;
            }

            if (lines.Count > 0 && !_cancel.IsCancellationRequested)
            {
                await _owner._replies.SendAsync(_start.Session, new PortalReply(MessageType, PortalLogPayloads.Appended(lines)), _cancel.Token).ConfigureAwait(false);
            }
        }
    }
}
