using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.WindowsLog;

/// <summary>Windows 이벤트 로그 항목 종류(PIPE-001 4.6절).</summary>
public enum EventLogEntryKind
{
    Warning,
    Error,
}

/// <summary>Windows 이벤트 로그 항목 하나. 범주는 늘 0이다(BR-62).</summary>
public sealed record EventLogEntry(EventLogEntryKind Kind, int EventId, string Message);

/// <summary>운영 로그 한 줄의 수준.</summary>
public enum LogSeverity
{
    Information,
    Warning,
    Error,
    Critical,
}

/// <summary>WriteToEventLog(BR-57). 주 로그의 수준은 실행 중에 바뀌므로 여기 두지 않고 ILogLevelControl에서 읽는다(BR-61).</summary>
public sealed record EventLogOutputOptions(bool Enabled);

/// <summary>쓸 곳(Windows 이벤트 로그), L515~L517을 남기는 로그, 초당 상한·60초 경고를 재는 시계.</summary>
public sealed record EventLogOutputPorts(IWindowsEventLog Target, IAgentLog Log, TimeProvider Clock);

/// <summary>Windows 이벤트 로그 포트(Application 로그). Infrastructure가 구현한다.</summary>
public interface IWindowsEventLog
{
    bool SourceExists(string source);

    void CreateSource(string source);

    void Write(string source, EventLogEntry entry);
}
