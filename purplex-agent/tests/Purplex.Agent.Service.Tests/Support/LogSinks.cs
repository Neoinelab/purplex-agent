using Purplex.Agent.Core.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>받은 로그 이벤트를 차례로 여러 받는 곳에 넘긴다. 순서가 중요한 시험을 위해 앞에 적은 곳이 먼저 받는다.</summary>
public sealed class TeeLogSink : ILogEventSink
{
    private readonly ILogEventSink[] _sinks;

    public TeeLogSink(params ILogEventSink[] sinks)
    {
        _sinks = sinks;
    }

    public void Emit(LogEvent logEvent)
    {
        foreach (var sink in _sinks)
        {
            sink.Emit(logEvent);
        }
    }
}

/// <summary>이벤트를 다른 Serilog 로거에 그대로 쓴다. 그 로거의 수준 설정이 줄을 거른다.</summary>
public sealed class LoggerSink : ILogEventSink
{
    private readonly ILogger _logger;

    public LoggerSink(ILogger logger)
    {
        _logger = logger;
    }

    public void Emit(LogEvent logEvent) => _logger.Write(logEvent);
}

/// <summary>
/// 에이전트 로그 포트의 줄을 실제 로그 파일(Serilog 로거)과 시험 기록기에 모두 남긴다. 파일에 먼저 쓴 뒤 기록하므로,
/// 기록기에 줄이 보이면 파일에는 이미 (수준이 허락하면) 써진 뒤이다.
/// </summary>
public sealed class TeeAgentLog : IAgentLog
{
    private readonly ILogger _file;
    private readonly IAgentLog _record;

    public TeeAgentLog(ILogger file, IAgentLog record)
    {
        _file = file;
        _record = record;
    }

    public void Information(string message)
    {
        _file.Information("{Message:l}", message);
        _record.Information(message);
    }

    public void Warning(string message)
    {
        _file.Warning("{Message:l}", message);
        _record.Warning(message);
    }

    public void Error(string message)
    {
        _file.Error("{Message:l}", message);
        _record.Error(message);
    }

    public void Critical(string message)
    {
        _file.Fatal("{Message:l}", message);
        _record.Critical(message);
    }
}
