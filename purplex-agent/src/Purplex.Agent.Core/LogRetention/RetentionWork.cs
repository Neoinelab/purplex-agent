namespace Purplex.Agent.Core.LogRetention;

/// <summary>
/// 한 회차 안에서 파일 하나를 압축하거나 지우고 수를 센다(LOG-001 BR-15~BR-20). 처리한 결과를 남은 목록에 바로 반영해
/// 적극 정리가 폴더를 다시 읽지 않고도 "회차 처음 목록 + 이 회차에 만든 .gz"만 보게 한다(BR-24).
/// </summary>
internal sealed class RetentionWork
{
    private readonly ILogFileStore _files;
    private readonly RetentionWarnings _warnings;
    private readonly CancellationToken _stop;
    private readonly List<RetentionTarget> _remaining = [];
    private int _compressed;
    private int _deleted;
    private int _skipped;
    private int _failed;
    private long _reducedBytes;

    public RetentionWork(ILogFileStore files, RetentionWarnings warnings, CancellationToken stop)
    {
        _files = files;
        _warnings = warnings;
        _stop = stop;
    }

    public bool Stopped { get; private set; }

    public IReadOnlyList<RetentionTarget> Remaining => _remaining;

    /// <summary>회차 처음에 읽은 정리 대상 목록을 남은 목록으로 삼는다.</summary>
    public void Load(IEnumerable<RetentionTarget> targets) => _remaining.AddRange(targets);

    public RetentionRoundResult ToResult() => new()
    {
        Compressed = _compressed,
        Deleted = _deleted,
        Skipped = _skipped,
        Failed = _failed,
        ReducedBytes = _reducedBytes,
        Stopped = Stopped,
    };

    /// <summary>압축하고, 이름 바꾸기가 끝난 뒤에만 원본을 지운다(BR-15). 원본 지우기는 지운 수에 넣지 않는다.</summary>
    public void Compress(RetentionTarget target)
    {
        if (CheckStop())
        {
            return;
        }

        var result = _files.Compress(target.FullPath, _stop);
        switch (result.Outcome)
        {
            case StoreOutcome.Done:
                AfterCompress(target, result);
                break;
            case StoreOutcome.InUse:
                _skipped++;
                break;
            case StoreOutcome.Failed:
                _failed++;
                _warnings.CompressFailed(target.FullPath, result.FailureType);
                break;
            default:
                Stopped = true;
                break;
        }
    }

    /// <summary>계획이나 적극 정리가 정한 지우기. 지운 수와 줄어든 바이트에 센다.</summary>
    public void Delete(RetentionTarget target)
    {
        if (CheckStop())
        {
            return;
        }

        if (Remove(target))
        {
            _deleted++;
            _reducedBytes += target.Length;
        }
    }

    /// <summary>지난 실행이 남긴 임시 압축 파일 지우기. 어느 수에도 넣지 않는다(BR-20).</summary>
    public void RemoveTemporary(string path)
    {
        if (CheckStop())
        {
            return;
        }

        var result = _files.Remove(path);
        if (result.Outcome == StoreOutcome.Failed)
        {
            _warnings.RemoveFailed(path, result.FailureType);
        }
        else if (result.Outcome == StoreOutcome.Done)
        {
            _warnings.RemoveSucceeded(path);
        }
    }

    private void AfterCompress(RetentionTarget original, StoreResult result)
    {
        _compressed++;
        _reducedBytes += original.Length - result.CompressedLength;
        _warnings.CompressSucceeded(original.FullPath);
        var packed = original with
        {
            FullPath = RetentionNameMatcher.CompressedNameOf(original.FullPath),
            IsCompressed = true,
            Length = result.CompressedLength,
        };
        if (Remove(original))
        {
            _remaining.Add(packed);
        }
    }

    /// <summary>지우기 결과를 수와 경고로 옮긴다. 지웠으면 true.</summary>
    private bool Remove(RetentionTarget target)
    {
        var result = _files.Remove(target.FullPath);
        switch (result.Outcome)
        {
            case StoreOutcome.Done:
                _warnings.RemoveSucceeded(target.FullPath);
                _remaining.RemoveAll(item => string.Equals(item.FullPath, target.FullPath, StringComparison.OrdinalIgnoreCase));
                return true;
            case StoreOutcome.InUse:
                _skipped++;
                return false;
            default:
                _failed++;
                _warnings.RemoveFailed(target.FullPath, result.FailureType);
                return false;
        }
    }

    private bool CheckStop()
    {
        if (_stop.IsCancellationRequested)
        {
            Stopped = true;
        }

        return Stopped;
    }
}
