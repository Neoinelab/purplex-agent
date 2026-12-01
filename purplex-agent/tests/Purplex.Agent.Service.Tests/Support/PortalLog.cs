using System.Globalization;
using Purplex.Agent.Core.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>모은 로그 한 줄. 문장, 수준, 템플릿 인자, 예외를 그대로 둔다.</summary>
public sealed record PortalLogLine(string Level, string Message, IReadOnlyList<string> Arguments, Exception? Exception);

/// <summary>
/// 에이전트 로그 포트(<see cref="IAgentLog"/>)와 Serilog 로거를 한 목록으로 모으는 기록기. 수준은 DBG·INF·WRN·ERR이다.
/// 포털 코드가 어느 쪽으로 남기든 같은 곳에서 본다. 디버그(L18)는 IAgentLog에 없으므로 Serilog 쪽으로만 온다. 
/// </summary>
public sealed class PortalLog : IAgentLog, ILogEventSink
{
    private readonly object _gate = new();
    private readonly List<PortalLogLine> _lines = [];

    public IReadOnlyList<PortalLogLine> Lines
    {
        get
        {
            lock (_gate)
            {
                return [.. _lines];
            }
        }
    }

    public IReadOnlyList<string> Texts(string level) => Lines.Where(line => line.Level == level).Select(line => line.Message).ToList();

    public IReadOnlyList<string> Debugs => Texts("DBG");

    public IReadOnlyList<string> Infos => Texts("INF");

    public IReadOnlyList<string> Warnings => Texts("WRN");

    public IReadOnlyList<string> Errors => Texts("ERR");

    public int CountOf(string level, string message) => Lines.Count(line => line.Level == level && line.Message == message);

    /// <summary>문장·인자·예외 메시지·스택 어디에도 글자가 없으면 참.</summary>
    public bool NeverMentions(string secret) => Lines.All(line =>
        !line.Message.Contains(secret, StringComparison.Ordinal)
        && line.Arguments.All(argument => !argument.Contains(secret, StringComparison.Ordinal))
        && (line.Exception is null || !line.Exception.ToString().Contains(secret, StringComparison.Ordinal)));

    public ILogger CreateLogger() => new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(this).CreateLogger();

    void IAgentLog.Information(string message) => Add(new PortalLogLine("INF", message, [], null));

    public void Warning(string message) => Add(new PortalLogLine("WRN", message, [], null));

    public void Error(string message) => Add(new PortalLogLine("ERR", message, [], null));

    public void Critical(string message) => Add(new PortalLogLine("FTL", message, [], null));

    public void Emit(LogEvent logEvent)
    {
        var level = logEvent.Level switch
        {
            LogEventLevel.Verbose or LogEventLevel.Debug => "DBG",
            LogEventLevel.Warning => "WRN",
            LogEventLevel.Error or LogEventLevel.Fatal => "ERR",
            _ => "INF",
        };
        var arguments = logEvent.Properties.Select(pair => pair.Value.ToString()).ToList();
        Add(new PortalLogLine(level, logEvent.RenderMessage(CultureInfo.InvariantCulture), arguments, logEvent.Exception));
    }

    private void Add(PortalLogLine line)
    {
        lock (_gate)
        {
            _lines.Add(line);
        }
    }
}
