using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 메모리 위의 가짜 로그 파일 저장소(LOG-001 4.1절 포트 <see cref="ILogFileStore"/>). 압축이 성공하면 <c>.gz</c> 항목을 만들고 원본은 그대로 둔다(원본은 라운드가 <c>Remove</c>로 지운다).
/// 목록 읽기 횟수와 압축·지우기 호출 순서를 남긴다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class FakeLogFileStore : ILogFileStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Dictionary<string, long>> _folders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Exception> _listFailures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _listCalls = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Queue<StoreResult>> _compressScript = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Queue<StoreResult>> _removeScript = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _compressed = [];
    private readonly List<string> _removed = [];

    /// <summary>압축 호출 순서(전체 경로).</summary>
    public IReadOnlyList<string> Compressed => Copy(_compressed);

    /// <summary>지우기 호출 순서(전체 경로). 임시 압축 파일 지우기도 들어간다.</summary>
    public IReadOnlyList<string> Removed => Copy(_removed);

    public void Add(string folder, string name, long length = 1000)
    {
        lock (_gate)
        {
            FolderOf(folder)[name] = length;
        }
    }

    public bool Has(string folder, string name)
    {
        lock (_gate)
        {
            return _folders.TryGetValue(folder, out var files) && files.ContainsKey(name);
        }
    }

    public IReadOnlyList<string> NamesIn(string folder)
    {
        lock (_gate)
        {
            return _folders.TryGetValue(folder, out var files) ? [.. files.Keys.OrderBy(name => name, StringComparer.OrdinalIgnoreCase)] : [];
        }
    }

    public int ListCalls(string folder)
    {
        lock (_gate)
        {
            return _listCalls.GetValueOrDefault(folder);
        }
    }

    /// <summary>이 폴더의 목록 읽기를 늘 이 예외로 실패시킨다.</summary>
    public void FailList(string folder, Exception failure)
    {
        lock (_gate)
        {
            _listFailures[folder] = failure;
        }
    }

    /// <summary>이 이름 파일의 압축 결과를 호출 차례대로 정한다. 다 쓰면 성공(압축 크기는 원본의 절반)이다.</summary>
    public void ScriptCompress(string name, params StoreResult[] results) => Script(_compressScript, name, results);

    /// <summary>이 이름 파일의 지우기 결과를 호출 차례대로 정한다. 다 쓰면 성공이다.</summary>
    public void ScriptRemove(string name, params StoreResult[] results) => Script(_removeScript, name, results);

    public IReadOnlyList<RetentionFileInfo> List(string folder)
    {
        lock (_gate)
        {
            _listCalls[folder] = _listCalls.GetValueOrDefault(folder) + 1;
            if (_listFailures.TryGetValue(folder, out var failure))
            {
                throw failure;
            }

            return _folders.TryGetValue(folder, out var files) ? [.. files.Select(pair => new RetentionFileInfo(pair.Key, pair.Value))] : [];
        }
    }

    public StoreResult Compress(string path, CancellationToken stop)
    {
        lock (_gate)
        {
            _compressed.Add(path);
            var (folder, name) = Split(path);
            var scripted = Next(_compressScript, name);
            var result = scripted ?? StoreResult.Done(FolderOf(folder).GetValueOrDefault(name) / 2);
            if (result.Outcome == StoreOutcome.Done)
            {
                FolderOf(folder)[name + ".gz"] = result.CompressedLength;
            }

            return result;
        }
    }

    public StoreResult Remove(string path)
    {
        lock (_gate)
        {
            _removed.Add(path);
            var (folder, name) = Split(path);
            var result = Next(_removeScript, name) ?? StoreResult.Done();
            if (result.Outcome == StoreOutcome.Done)
            {
                FolderOf(folder).Remove(name);
            }

            return result;
        }
    }

    private static (string Folder, string Name) Split(string path) => (Path.GetDirectoryName(path)!, Path.GetFileName(path));

    private static StoreResult? Next(Dictionary<string, Queue<StoreResult>> script, string name) =>
        script.TryGetValue(name, out var queue) && queue.Count > 0 ? queue.Dequeue() : null;

    private static void Script(Dictionary<string, Queue<StoreResult>> script, string name, StoreResult[] results) =>
        script[name] = new Queue<StoreResult>(results);

    private Dictionary<string, long> FolderOf(string folder)
    {
        if (!_folders.TryGetValue(folder, out var files))
        {
            files = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            _folders[folder] = files;
        }

        return files;
    }

    private List<string> Copy(List<string> source)
    {
        lock (_gate)
        {
            return [.. source];
        }
    }
}

/// <summary>
/// 사용률을 차례로 돌려주는 가짜 드라이브 용량(<see cref="IFolderDriveUsage"/>). 목록을 다 쓰면 마지막 값을 계속 돌려준다. 읽은 횟수를 센다.
/// 전체를 10000으로 두어 정수 사용률이 그대로 나오게 한다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class ScriptedFolderDrive : IFolderDriveUsage
{
    private readonly object _gate = new();
    private Queue<int> _percents;
    private int _last;
    private Exception? _failure;
    private bool _emptyTotal;
    private int _reads;

    public ScriptedFolderDrive(params int[] percents)
    {
        _percents = new Queue<int>(percents.Length == 0 ? [50] : percents);
        _last = _percents.Peek();
    }

    public int Reads => Volatile.Read(ref _reads);

    /// <summary>다음 읽기부터 이 사용률을 차례로 돌려준다. 실패 설정은 지운다.</summary>
    public void Script(params int[] percents)
    {
        lock (_gate)
        {
            _percents = new Queue<int>(percents);
            _last = percents[^1];
            _failure = null;
            _emptyTotal = false;
        }
    }

    /// <summary>읽을 때마다 이 예외를 던진다.</summary>
    public void FailWith(Exception failure)
    {
        lock (_gate)
        {
            _failure = failure;
        }
    }

    /// <summary>읽을 때마다 전체 0을 돌려준다.</summary>
    public void ReturnEmptyTotal()
    {
        lock (_gate)
        {
            _emptyTotal = true;
        }
    }

    public DiskSpace Read(string folder)
    {
        Interlocked.Increment(ref _reads);
        lock (_gate)
        {
            if (_failure is not null)
            {
                throw _failure;
            }

            if (_emptyTotal)
            {
                return new DiskSpace(0, 0);
            }

            var percent = _percents.Count > 0 ? _percents.Dequeue() : _last;
            _last = percent;
            return new DiskSpace(10000, 10000 - (percent * 100L));
        }
    }
}
