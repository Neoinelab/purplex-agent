using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.WindowsLog;

namespace Purplex.Agent.Service.Logging;

/// <summary>
/// 운영 로그를 주 로그에 남기고 경고 이상은 Windows 이벤트 로그 출력에도 넘긴다(PIPE-001 BR-61).
/// 수준 조건, 꺼짐, L515~L517 제외는 모두 출력(<see cref="WindowsEventLogOutput"/>)이 한 곳에서 정한다.
/// </summary>
public sealed class EventLogCopyingLog : IAgentLog
{
    private readonly IAgentLog _inner;
    private readonly WindowsEventLogOutput _output;

    public EventLogCopyingLog(IAgentLog inner, WindowsEventLogOutput output)
    {
        _inner = inner;
        _output = output;
    }

    public void Information(string message) => _inner.Information(message);

    public void Warning(string message)
    {
        _inner.Warning(message);
        _output.OnLog(LogSeverity.Warning, message);
    }

    public void Error(string message)
    {
        _inner.Error(message);
        _output.OnLog(LogSeverity.Error, message);
    }

    public void Critical(string message)
    {
        _inner.Critical(message);
        _output.OnLog(LogSeverity.Critical, message);
    }
}
