using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>로그 폴더가 있는 드라이브의 용량(PORTAL-003 BR-11). 구하지 못하면 예외를 던지고 호출한 쪽이 허용으로 다룬다.</summary>
public sealed class LogDriveUsage : ILogDriveUsage
{
    private readonly string _logPath;

    public LogDriveUsage(string logPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(logPath);
        _logPath = logPath;
    }

    public DiskSpace Read() => DriveSpaceReader.Of(_logPath);
}
