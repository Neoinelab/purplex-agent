using System.Text.Json;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>log_level_change 요청을 판단하고 수준을 적용한다(BR-4, BR-10~BR-14).</summary>
public sealed class LogLevelHandler
{
    private readonly ILogLevelControl _control;
    private readonly ILogDriveUsage _drive;
    private readonly int _thresholdPercent;

    public LogLevelHandler(ILogLevelControl control, ILogDriveUsage drive, int thresholdPercent)
    {
        _control = control;
        _drive = drive;
        _thresholdPercent = thresholdPercent;
    }

    /// <summary>content는 PortalMessage.Content. 성공하면 응답을 만들기 전에 control.Apply로 적용한다.</summary>
    public PortalLogReply Handle(string content)
    {
        var previous = _control.Current;
        var field = LogRequestContent.Field(content, "level");
        if (field is not { ValueKind: JsonValueKind.String } || string.IsNullOrEmpty(field.Value.GetString()))
        {
            return Reject(previous, PortalLogMessages.LevelMissing, []);
        }

        var text = field.Value.GetString()!;
        if (!PortalLogLevels.TryRead(text, out var level))
        {
            return Reject(previous, PortalLogMessages.LevelNotAllowed(text), []);
        }

        var logs = new List<PortalLogEntry>();
        if (level == AgentLogLevel.Debug && BlockedByDisk(logs) is { } used)
        {
            return Reject(previous, PortalLogMessages.DiskBlocked(used, _thresholdPercent), logs);
        }

        _control.Apply(level);
        var before = PortalLogLevels.Text(previous);
        var after = PortalLogLevels.Text(level);
        logs.Add(new PortalLogEntry(PortalLogSeverity.Information, PortalLogMessages.LevelChanged(before, after)));
        var payload = PortalLogPayloads.LevelChange(new LevelChangeResult(true, string.Empty, before, after));
        return new PortalLogReply([payload], logs);
    }

    /// <summary>기준 이상이면 그 사용률(정수), 아니면 null이다. 구하지 못하면 허용하고 경고를 남긴다(BR-14).</summary>
    private int? BlockedByDisk(List<PortalLogEntry> logs)
    {
        try
        {
            var disk = _drive.Read();
            // 전체가 0이면 예전처럼 나누기 예외로 다루어 같은 경고(예외 형식 이름)가 남게 한다.
            var used = DiskUsagePercent.Of(disk) ?? throw new DivideByZeroException();
            return used >= _thresholdPercent ? used : null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or DivideByZeroException)
        {
            logs.Add(new PortalLogEntry(PortalLogSeverity.Warning, PortalLogMessages.DriveUnknown(failure)));
            return null;
        }
    }

    private static PortalLogReply Reject(AgentLogLevel previous, string message, List<PortalLogEntry> logs)
    {
        var current = PortalLogLevels.Text(previous);
        var payload = PortalLogPayloads.LevelChange(new LevelChangeResult(false, message, current, current));
        logs.Add(new PortalLogEntry(PortalLogSeverity.Warning, PortalLogMessages.LevelRejected(message)));
        return new PortalLogReply([payload], logs);
    }
}
