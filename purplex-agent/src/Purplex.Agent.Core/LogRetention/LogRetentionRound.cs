using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.LogRetention;

/// <summary>
/// 로그 정리 회차 한 번(LOG-001 BR-30): 임시 압축 파일 지우기, 목록 읽기, 보통 정리, 드라이브별 적극 정리, 요약.
/// 인스턴스가 L602~L607·L609의 "한 번만" 상태를 회차 사이에 기억하므로 서비스가 하나를 계속 쓴다. 한 번에 한 회차만 돈다.
/// </summary>
public sealed class LogRetentionRound
{
    private readonly RetentionOptions _options;
    private readonly ILogFileStore _files;
    private readonly IAgentLog _log;
    private readonly RetentionWarnings _warnings;
    private readonly RetentionUsageReader _usage;
    private readonly RetentionDriveStates _states;
    private readonly RetentionScanner _scanner;
    private readonly IReadOnlyList<DriveGroup> _drives;

    public LogRetentionRound(RetentionOptions options, RetentionDiskPorts disks, IAgentLog log)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(disks);
        ArgumentNullException.ThrowIfNull(log);
        _options = options;
        _files = disks.Files;
        _log = log;
        _warnings = new RetentionWarnings(log);
        _usage = new RetentionUsageReader(disks.Drives, _warnings);
        _states = new RetentionDriveStates(log, options.ThresholdPercent);
        var mainFolder = Path.GetDirectoryName(options.MainLogPath) ?? string.Empty;
        _scanner = new RetentionScanner(
            [
                new RetentionSource(mainFolder, RetentionNameMatcher.ForMainLog(options.MainLogPath)),
                new RetentionSource(options.SentFolder, RetentionNameMatcher.ForSentEvents()),
            ],
            disks.Files,
            _warnings);
        _drives = RetentionDrives.Group(mainFolder, options.SentFolder);
    }

    /// <summary>
    /// 목록 읽기 실패(IOException·UnauthorizedAccessException)는 그 폴더만 뺀다. 그 밖의 예외는 그대로 던지고 작업이 L608로 남긴다(BR-34).
    /// 멈춤 요청이면 Stopped인 결과를 돌려주고 요약을 남기지 않는다(BR-32).
    /// </summary>
    public RetentionRoundResult Run(DateOnly today, CancellationToken stop)
    {
        var scan = _scanner.Scan();
        var work = new RetentionWork(_files, _warnings, stop);
        work.Load(scan.Targets);
        _warnings.Forget(scan.ListedFolders, scan.Targets.Select(target => target.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase));

        if (!CleanTemporaries(scan, work) || !RunRegular(scan, today, work) || !RunAggressive(today, work))
        {
            return work.ToResult();
        }

        var result = work.ToResult();
        if (RetentionLogText.Summary(result) is { } summary)
        {
            _log.Information(summary);
        }

        return result;
    }

    private static bool CleanTemporaries(RetentionScan scan, RetentionWork work)
    {
        foreach (var path in scan.TemporaryPaths)
        {
            work.RemoveTemporary(path);
        }

        return !work.Stopped;
    }

    private bool RunRegular(RetentionScan scan, DateOnly today, RetentionWork work)
    {
        foreach (var step in RetentionPlanner.Regular(scan.Targets, today, _options.Policy))
        {
            switch (step.Action)
            {
                case RetentionAction.Compress:
                    work.Compress(step.Target);
                    break;
                case RetentionAction.Delete:
                    work.Delete(step.Target);
                    break;
                default:
                    break;
            }

            if (work.Stopped)
            {
                return false;
            }
        }

        return true;
    }

    private bool RunAggressive(DateOnly today, RetentionWork work)
    {
        var cleaner = new RetentionAggressiveCleaner(work, _usage, _states);
        foreach (var group in _drives)
        {
            cleaner.Run(group, today);
            if (work.Stopped)
            {
                return false;
            }
        }

        return true;
    }
}
