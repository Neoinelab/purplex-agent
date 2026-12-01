using Purplex.Agent.Core.WindowsLog;
using Purplex.Agent.Infrastructure.WindowsLog;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.WindowsLog;

/// <summary>실제 Application 로그에 항목을 쓴다(PIPE-001 BR-58·BR-62). eventLog.source가 있을 때만 돌고, 원본을 만들거나 지우지 않는다.</summary>
public sealed class WindowsEventLogIntegrationTests
{
    // Scenario: PIPE-001/S-61 실제 Application 로그에 항목을 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-61")]
    public void Write_TwoWarnings_ReadBackFromApplicationLog()
    {
        var source = IntegrationValues.Require("eventLog.source");
        var stamp = Guid.NewGuid().ToString("N");
        var warning = new EventLogEntry(EventLogEntryKind.Warning, 1001, $"시험 경고 {stamp}");
        var blocked = new EventLogEntry(EventLogEntryKind.Warning, 2001, $"{{\"operation\":\"search\",\"stamp\":\"{stamp}\"}}");
        var writer = new WindowsEventLogWriter();

        writer.Write(source, warning);
        writer.Write(source, blocked);

        using var log = new System.Diagnostics.EventLog("Application");
        var mine = log.Entries.Cast<System.Diagnostics.EventLogEntry>()
            .Where(entry => entry.Source == source && entry.Message.Contains(stamp, StringComparison.Ordinal))
            .Select(entry => (entry.EntryType, (int)entry.InstanceId, entry.Message))
            .ToList();
        Assert.Equal(
            [(System.Diagnostics.EventLogEntryType.Warning, 1001, warning.Message), (System.Diagnostics.EventLogEntryType.Warning, 2001, blocked.Message)],
            mine);
    }
}
