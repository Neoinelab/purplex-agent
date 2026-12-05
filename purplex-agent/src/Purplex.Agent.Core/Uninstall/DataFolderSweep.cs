using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>데이터 폴더를 훑은 결과. 경로는 데이터 폴더 기준 상대 경로다.</summary>
internal sealed record SweepReport(int Deleted, IReadOnlyList<string> Failures, IReadOnlyList<string> Kept);

/// <summary>
/// 데이터 폴더 안을 지운다(INS-003 BR-33·BR-35). 연결 지점은 따라 들어가지 않고, 파일이 든 인증서 폴더와 제거 기록은 남긴다.
/// 데이터 폴더 자체는 뒤이어 제거 기록을 쓰므로 지우지 않는다(BR-21). 한 번만 쓰는 객체다.
/// </summary>
internal sealed class DataFolderSweep
{
    private readonly IUninstallFiles _files;
    private readonly string _root;
    private readonly IReadOnlySet<string> _certificateFolders;
    private readonly List<string> _failures = [];
    private readonly List<string> _kept = [];
    private int _deleted;

    public DataFolderSweep(IUninstallFiles files, string root, IReadOnlySet<string> certificateFolders)
    {
        _files = files;
        _root = root;
        _certificateFolders = certificateFolders;
    }

    public SweepReport Run()
    {
        var logPath = Path.Combine(_root, UninstallFileNames.Log);
        foreach (var entry in Ordered(_root))
        {
            var isLog = entry.Kind == SetupFolderKind.File && string.Equals(entry.Path, logPath, StringComparison.OrdinalIgnoreCase);
            if (!isLog)
            {
                TryRemove(entry);
            }
        }

        return new SweepReport(_deleted, _failures, _kept);
    }

    private IEnumerable<DataEntry> Ordered(string directory) =>
        _files.Entries(directory).OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase);

    // 거짓이면 항목이 남았다는 뜻이다. 남은 항목의 상위 폴더는 지우려 하지 않아 실패 수가 부풀지 않는다.
    private bool TryRemove(DataEntry entry)
    {
        try
        {
            if (entry.Kind == SetupFolderKind.Directory)
            {
                if (_certificateFolders.Contains(entry.Path) && HasContent(entry.Path))
                {
                    _kept.Add(Relative(entry.Path));
                    return false;
                }

                if (!TryEmpty(entry.Path))
                {
                    return false;
                }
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

    // 빈 폴더만 겹겹이 있는 인증서 폴더에는 고객이 넣은 것이 없다.
    private bool HasContent(string directory) =>
        _files.Entries(directory).Any(entry => entry.Kind != SetupFolderKind.Directory || HasContent(entry.Path));

    private string Relative(string path) => Path.GetRelativePath(_root, path);
}
