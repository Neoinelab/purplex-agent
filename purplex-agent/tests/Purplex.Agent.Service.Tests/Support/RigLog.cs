using System.Globalization;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Serilog.Core;
using Serilog.Events;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 시작 경로 시험의 로그 모음. 에이전트 로그 포트(<see cref="IAgentLog"/>)와 호스트의 Serilog 로거가 같은 목록에 수준별로 쌓인다.
/// 시작 때 규칙 거부 경고가 남는 순간은 호출 순서에 "RPC 거부 경고"로 적고, 정한 경고를 한 번만 예외로 터뜨릴 수 있다.
/// </summary>
public sealed class RigLog : IAgentLog
{
    private const string RejectionPrefix = "RPC 시작 때 규칙 파일을 거부했습니다";

    private readonly object _gate = new();
    private readonly List<(string Level, string Message)> _lines = [];
    private readonly CallOrder _order;
    private string? _throwMatch;
    private Exception? _throwWith;

    public RigLog(CallOrder order)
    {
        _order = order;
    }

    public IReadOnlyList<string> All => Select(_ => true);

    public IReadOnlyList<string> Infos => Select(level => level == "INF");

    public IReadOnlyList<string> Warnings => Select(level => level == "WRN");

    public IReadOnlyList<string> Errors => Select(level => level == "ERR");

    /// <summary>글자를 포함한 다음 경고 한 번을 남긴 뒤 예외를 던진다(주기 처리 항목의 예외 시험용).</summary>
    public void ThrowOnceOnWarning(string contains, Exception exception)
    {
        lock (_gate)
        {
            _throwMatch = contains;
            _throwWith = exception;
        }
    }

    public void Information(string message) => Record("INF", message);

    public void Warning(string message)
    {
        Record("WRN", message);
        Exception? pending = null;
        lock (_gate)
        {
            if (_throwMatch is not null && message.Contains(_throwMatch, StringComparison.Ordinal))
            {
                pending = _throwWith;
                _throwMatch = null;
                _throwWith = null;
            }
        }

        if (pending is not null)
        {
            throw pending;
        }
    }

    public void Error(string message) => Record("ERR", message);

    public void Critical(string message) => Record("FTL", message);

    internal void Record(string level, string message)
    {
        if (level == "WRN" && message.StartsWith(RejectionPrefix, StringComparison.Ordinal))
        {
            _order.Add("RPC 거부 경고");
        }

        lock (_gate)
        {
            _lines.Add((level, message));
        }
    }

    private List<string> Select(Func<string, bool> level)
    {
        lock (_gate)
        {
            return _lines.Where(line => level(line.Level)).Select(line => line.Message).ToList();
        }
    }
}

/// <summary>호스트의 Serilog 로거가 남기는 줄을 <see cref="RigLog"/>로 모으는 받는 곳.</summary>
public sealed class RigSink : ILogEventSink
{
    private readonly RigLog _log;

    public RigSink(RigLog log)
    {
        _log = log;
    }

    public void Emit(LogEvent logEvent)
    {
        var level = logEvent.Level switch
        {
            LogEventLevel.Warning => "WRN",
            LogEventLevel.Error or LogEventLevel.Fatal => "ERR",
            _ => "INF",
        };
        _log.Record(level, logEvent.RenderMessage(CultureInfo.InvariantCulture));
    }
}
