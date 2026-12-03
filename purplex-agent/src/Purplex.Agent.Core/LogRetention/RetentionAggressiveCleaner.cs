namespace Purplex.Agent.Core.LogRetention;

/// <summary>
/// 적극 정리(LOG-001 BR-23~BR-25). 사용률이 기준 이상이면 나이 1 이상 파일을 모두 압축하고, 그래도 이상이면 오래된 것부터
/// 하나씩 지우며 매번 사용률을 다시 구한다. 후보는 회차 처음 목록과 이 회차에 만든 .gz뿐이라 사용률 구하기는 "후보 수 + 2"번을 넘지 않는다.
/// </summary>
internal sealed class RetentionAggressiveCleaner
{
    private readonly RetentionWork _work;
    private readonly RetentionUsageReader _usage;
    private readonly RetentionDriveStates _states;

    public RetentionAggressiveCleaner(RetentionWork work, RetentionUsageReader usage, RetentionDriveStates states)
    {
        _work = work;
        _usage = usage;
        _states = states;
    }

    public void Run(DriveGroup group, DateOnly today)
    {
        if (_usage.Read(group) is not { } first)
        {
            return;
        }

        if (first < _states.Threshold)
        {
            _states.Below(group.Root, first);
            return;
        }

        _states.Over(group.Root, first);
        foreach (var target in Candidates(group, today).Where(target => !target.IsCompressed).ToList())
        {
            _work.Compress(target);
            if (_work.Stopped)
            {
                return;
            }
        }

        if (!StillOver(group, out var percent))
        {
            return;
        }

        foreach (var target in Candidates(group, today).ToList())
        {
            _work.Delete(target);
            if (_work.Stopped || !StillOver(group, out percent))
            {
                return;
            }
        }

        _states.Exhausted(group.Root, percent);
    }

    /// <summary>사용률을 다시 구해 기준 이상이면 true. 기준 아래가 되면 L606을 남기고 false, 구하지 못해도 false다.</summary>
    private bool StillOver(DriveGroup group, out int percent)
    {
        percent = 0;
        if (_usage.Read(group) is not { } current)
        {
            return false;
        }

        percent = current;
        if (current >= _states.Threshold)
        {
            return true;
        }

        _states.Below(group.Root, current);
        return false;
    }

    private IEnumerable<RetentionTarget> Candidates(DriveGroup group, DateOnly today) =>
        RetentionPlanner.InOrder(_work.Remaining.Where(target =>
            RetentionAge.Of(today, target.Date) >= 1
            && group.Folders.Contains(Path.GetDirectoryName(target.FullPath) ?? string.Empty, StringComparer.OrdinalIgnoreCase)));
}
