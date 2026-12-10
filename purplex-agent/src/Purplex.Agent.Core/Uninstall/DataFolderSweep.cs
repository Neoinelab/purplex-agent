using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>데이터 폴더를 훑은 결과. 경로는 데이터 폴더 기준 상대 경로다.</summary>
internal sealed record SweepReport(int Deleted, IReadOnlyList<string> Failures);

/// <summary>
/// 데이터 폴더 안을 지운다(INS-003 BR-33·BR-35). 연결 지점은 따라 들어가지 않고, 남기라고 받은 폴더는 안도 건드리지 않는다.
/// 데이터 폴더 자체는 지우지 않는다. 한 번만 쓰는 객체다.
/// </summary>
internal sealed class DataFolderSweep
{
    private readonly IUninstallFiles _files;
    private readonly string _root;
    private readonly IReadOnlySet<string> _keptFolders;
    private readonly List<string> _failures = [];
    private int _deleted;

    public DataFolderSweep(IUninstallFiles files, string root, IReadOnlySet<string> keptFolders)
    {
        _files = files;
        _root = root;
        _keptFolders = keptFolders;
    }

    public SweepReport Run()
    {
        foreach (var entry in Ordered(_root))
        {
            TryRemove(entry);
        }

        return new SweepReport(_deleted, _failures);
    }

    private IEnumerable<DataEntry> Ordered(string directory) =>
        _files.Entries(directory).OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase);

    // 거짓이면 항목이 남았다는 뜻이다. 남은 항목의 상위 폴더는 지우려 하지 않아 실패 수가 부풀지 않는다.
    private bool TryRemove(DataEntry entry)
    {
        try
        {
            if (entry.Kind == SetupFolderKind.Directory && (_keptFolders.Contains(entry.Path) || !TryEmpty(entry.Path)))
            {
                return false;
            }

            DataEntryRemoval.Delete(_files, entry);
            _deleted++;
            return true;
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            _failures.Add($"지우지 못함: {Relative(entry.Path)} ({exception.GetType().Name})");
            return false;
        }
    }

    private bool TryEmpty(string directory)
    {
        var emptied = true;
        foreach (var child in Ordered(directory))
        {
            emptied &= TryRemove(child);
        }

        return emptied;
    }

    private string Relative(string path) => Path.GetRelativePath(_root, path);
}
