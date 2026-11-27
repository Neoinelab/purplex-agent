using Serilog.Core;
using Serilog.Events;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>받는 곳이 나중에 정해질 때 쓰는 연결 고리. 시험 도구가 로거를 먼저 만들고 기록기는 뒤에 만든다.</summary>
public sealed class ForwardingSink : ILogEventSink
{
    public ILogEventSink? Target { get; set; }

    public void Emit(LogEvent logEvent) => Target?.Emit(logEvent);
}
