using System.Diagnostics;
using Purplex.Agent.Core.WindowsLog;
using EventLogEntry = Purplex.Agent.Core.WindowsLog.EventLogEntry;

namespace Purplex.Agent.Infrastructure.WindowsLog;

/// <summary>
/// Windows Application 로그 쓰기와 원본 등록(PIPE-001 BR-58~BR-60, BR-62). 범주는 0이다.
/// 원본 등록은 레지스트리 쓰기라 관리자 권한이 필요하다. 실패는 예외 그대로 Core(WindowsEventLogOutput)에 넘겨 L515·L516으로 남기게 한다.
/// </summary>
public sealed class WindowsEventLogWriter : IWindowsEventLog
{
    private const string LogName = "Application";

    public bool SourceExists(string source) => EventLog.SourceExists(source);

    public void CreateSource(string source) => EventLog.CreateEventSource(new EventSourceCreationData(source, LogName));

    public void Write(string source, EventLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        EventLog.WriteEntry(source, entry.Message, KindOf(entry.Kind), entry.EventId, category: 0);
    }

    private static EventLogEntryType KindOf(EventLogEntryKind kind) =>
        kind == EventLogEntryKind.Error ? EventLogEntryType.Error : EventLogEntryType.Warning;
}
