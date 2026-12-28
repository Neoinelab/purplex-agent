using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Logging;

/// <summary>디스크 사용률에 따라 로그 파일에 쓸 수 있는 줄.</summary>
public enum LogDiskRoom
{
    All,
    WarningsOnly,
    None,
}

/// <summary>
/// 로그가 DC의 디스크를 채우지 않게 한다(FR-PIPE-10). 90%부터는 원인을 찾는 데 필요한 경고 이상만, 95%부터는 아무것도 쓰지 않는다.
/// 용량을 읽지 못하면 막지 않는다. 로그가 모두 사라지면 그 고장도 찾을 수 없기 때문이다.
/// </summary>
public sealed class LogDiskGate
{
    private const int WarningsOnlyPercent = 90;
    private const int NonePercent = 95;
    private static readonly TimeSpan ReadAgain = TimeSpan.FromSeconds(1);

    private readonly object _gate = new();
    private readonly ILogDriveUsage _drive;
    private readonly TimeProvider _clock;
    private long? _readAt;
    private LogDiskRoom _room;

    public LogDiskGate(ILogDriveUsage drive, TimeProvider clock)
    {
        _drive = drive;
        _clock = clock;
    }

    /// <summary>지금 쓸 수 있는 줄. 줄마다 용량을 읽지 않도록 1초 동안 같은 답을 준다.</summary>
    public LogDiskRoom Room()
    {
        lock (_gate)
        {
            if (_readAt is not { } last || _clock.GetElapsedTime(last) >= ReadAgain)
            {
                _room = ReadRoom();
                _readAt = _clock.GetTimestamp();
            }

            return _room;
        }
    }

    private LogDiskRoom ReadRoom()
    {
        DiskSpace space;
        try
        {
            space = _drive.Read();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return LogDiskRoom.All;
        }

        if (WalDiskGuard.Allows(space, 0, WarningsOnlyPercent))
        {
            return LogDiskRoom.All;
        }

        return WalDiskGuard.Allows(space, 0, NonePercent) ? LogDiskRoom.WarningsOnly : LogDiskRoom.None;
    }
}
