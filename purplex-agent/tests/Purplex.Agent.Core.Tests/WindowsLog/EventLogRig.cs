using Purplex.Agent.Core.WindowsLog;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Fakes.Portal;

namespace Purplex.Agent.Core.Tests.WindowsLog;

/// <summary>
/// 실제 WindowsEventLogOutput에 가짜 Windows 이벤트 로그·시계를 붙인 시험 도구(PIPE-001 BR-74).
/// 출력이 남기는 운영 로그는 서비스처럼 다시 출력으로 들어가게 이어, 되풀이 경고를 막는지 볼 수 있다.
/// 주 로그의 수준은 가짜 수준 제어(<see cref="Level"/>)가 들고, 시험이 실행 중에 바꿀 수 있다(BR-61).
/// </summary>
public sealed class EventLogRig : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly LoopLog _log;
    private Task? _run;

    public EventLogRig(bool enabled, AgentLogLevel level = AgentLogLevel.Information)
    {
        _log = new LoopLog(Log);
        Level = new FakeLogLevelControl(level);
        Output = new WindowsEventLogOutput(new EventLogOutputOptions(enabled), Level, new EventLogOutputPorts(Target, _log, Clock));
        _log.Output = Output;
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public FakeWindowsEventLog Target { get; } = new();

    public FakeLogLevelControl Level { get; }

    public WindowsEventLogOutput Output { get; }

    public IReadOnlyList<EventLogEntry> Entries => [.. Target.Written.Select(written => written.Entry)];

    /// <summary>배경 쓰기를 돌린다.</summary>
    public void Run() => _run ??= Task.Run(() => Output.RunAsync(_stop.Token));

    public bool WaitForWritten(int count) => SpinWait.SpinUntil(() => Target.Written.Count >= count, TimeSpan.FromSeconds(10));

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        if (_run is not null)
        {
            await Task.WhenAny(_run, Task.Delay(TimeSpan.FromSeconds(10)));
        }

        _stop.Dispose();
    }

    /// <summary>출력이 남기는 경고를 모으고, 서비스의 로그 복사처럼 다시 출력에 넘긴다.</summary>
    private sealed class LoopLog(ListAgentLog record) : IAgentLog
    {
        public WindowsEventLogOutput? Output { get; set; }

        public void Information(string message) => ((IAgentLog)record).Information(message);

        public void Warning(string message)
        {
            record.Warning(message);
            Output?.OnLog(LogSeverity.Warning, message);
        }

        public void Error(string message)
        {
            record.Error(message);
            Output?.OnLog(LogSeverity.Error, message);
        }

        public void Critical(string message)
        {
            record.Critical(message);
            Output?.OnLog(LogSeverity.Critical, message);
        }
    }
}
