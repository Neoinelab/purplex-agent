using System.Diagnostics;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Infrastructure.WindowsLog;

/// <summary>제거 때 이벤트 로그 원본 등록을 지운다(INS-003 BR-37). 이미 남은 이벤트 항목은 지우지 않는다.</summary>
public sealed class WindowsEventSourceRegistry : IEventSourceRegistry
{
    public bool SourceExists(string source) => EventLog.SourceExists(source);

    public void DeleteSource(string source) => EventLog.DeleteEventSource(source);
}
