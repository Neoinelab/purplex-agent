using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>가짜 프로세스 계정. 기본은 SYSTEM이다. Service.Tests와 Integration.Tests도 이 파일을 링크해서 쓴다.</summary>
public sealed class FakeRunningAccount : IRunningAccount
{
    public string Sid { get; set; } = "S-1-5-18";
}

/// <summary>가짜 서비스 상태. 시나리오가 정한 값 하나를 계속 돌려준다.</summary>
public sealed class FakeAgentServiceProbe : IAgentServiceProbe
{
    public AgentServiceState State { get; set; } = AgentServiceState.Stopped;

    public AgentServiceState Read() => State;
}

/// <summary>가짜 빼기 신호. <see cref="OpenError"/>가 0이면 열려서 켜지고, 아니면 그 Windows 오류 코드를 돌려준다.</summary>
public sealed class FakeUnloadTrigger : IUnloadTrigger
{
    private int _raised;

    public uint OpenError { get; set; }

    /// <summary>신호를 켠 횟수.</summary>
    public int Raised => Volatile.Read(ref _raised);

    public uint OpenAndSet()
    {
        if (OpenError == 0)
        {
            Interlocked.Increment(ref _raised);
        }

        return OpenError;
    }
}

/// <summary>가짜 LSASS 모듈 목록. 처음 읽은 뒤 흐른 시간마다 정한 목록을 돌려주고 읽은 시각을 기록한다.</summary>
public sealed class FakeLsassModules : ILsassModuleList
{
    private readonly TimeProvider _clock;
    private readonly DateTimeOffset _start;
    private readonly List<TimeSpan> _readAt = [];

    public FakeLsassModules(TimeProvider clock)
    {
        _clock = clock;
        _start = clock.GetUtcNow();
    }

    /// <summary>흐른 시간에 따른 읽기 결과. 기본은 우리 DLL이 없는 목록이다.</summary>
    public Func<TimeSpan, LsassModulePaths> Script { get; set; } = _ => Loaded(@"C:\Windows\System32\lsass.exe");

    public IReadOnlyList<TimeSpan> ReadAt
    {
        get { lock (_readAt) { return _readAt.ToList(); } }
    }

    public static LsassModulePaths Loaded(params string[] paths) => new(paths, 0);

    public static LsassModulePaths Unreadable(uint errorCode) => new(null, errorCode);

    public LsassModulePaths Read()
    {
        var elapsed = _clock.GetUtcNow() - _start;
        lock (_readAt)
        {
            _readAt.Add(elapsed);
        }

        return Script(elapsed);
    }
}

/// <summary>"모두 지우기"만 흉내 내는 가짜 필터 엔진. 정리 명령이 다른 연산을 부르면 예외로 드러난다.</summary>
public sealed class ScriptedFilterRemoval : IPlatformFilterEngine
{
    public EngineResult<EngineRemoval> Result { get; set; } = EngineResult<EngineRemoval>.Ok(new EngineRemoval(new EngineCounts(3, 3), true, true));

    public int RemoveAllCalls { get; private set; }

    public EngineResult<EngineRemoval> RemoveAll()
    {
        RemoveAllCalls++;
        return Result;
    }

    public EngineResult<OpnumProbeResult> ProbeOpnumSupport() => throw new NotSupportedException();

    public EngineResult<EngineCounts> Apply(PlatformFilterPlan plan) => throw new NotSupportedException();

    public EngineResult<EngineCounts> RemoveOwnFilters() => throw new NotSupportedException();

    public EngineResult<EngineSnapshot> ReadOwn() => throw new NotSupportedException();
}

/// <summary>가짜 Windows 이벤트 로그 원본. 없는 원본을 지우라고 하면 실제 Windows처럼 예외다.</summary>
public sealed class FakeEventSources : IEventSourceRegistry
{
    public bool Exists { get; set; } = true;

    public Exception? DeleteFailure { get; set; }

    public List<string> Deleted { get; } = [];

    public bool SourceExists(string source) => Exists;

    public void DeleteSource(string source)
    {
        if (DeleteFailure is not null)
        {
            throw DeleteFailure;
        }

        if (!Exists)
        {
            throw new InvalidOperationException("원본이 없습니다");
        }

        Exists = false;
        Deleted.Add(source);
    }
}

/// <summary>
/// 메모리 위의 가짜 폴더 나무. 폴더 상태(<see cref="ISetupSecurity"/>)와 목록·지우기(<see cref="IUninstallFiles"/>)를 함께 흉내 낸다.
/// 연결 지점 아래에도 항목을 둘 수 있어, 따라 들어가면 그 항목이 지워진 것으로 드러난다.
/// </summary>
public sealed class MemoryDataTree : IUninstallFiles, ISetupSecurity
{
    private readonly Dictionary<string, SetupFolderState> _items = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Deleted { get; } = [];

    public void Add(string path, SetupFolderKind kind, SetupOwner owner = SetupOwner.Administrators) =>
        _items[path] = new SetupFolderState(kind, owner);

    public bool Contains(string path) => _items.ContainsKey(path);

    public SetupFolderState Inspect(string path) =>
        _items.TryGetValue(path, out var state) ? state : new SetupFolderState(SetupFolderKind.Missing, SetupOwner.Administrators);

    public void Apply(SetupAclRequest request) => throw new NotSupportedException();

    public IReadOnlyList<DataEntry> Entries(string directory) => _items
        .Where(item => string.Equals(Path.GetDirectoryName(item.Key), directory, StringComparison.OrdinalIgnoreCase))
        .Select(item => new DataEntry(item.Key, item.Value.Kind))
        .ToList();

    public void DeleteFile(string path) => Remove(path);

    public void DeleteDirectory(string path)
    {
        if (Inspect(path).Kind != SetupFolderKind.ReparsePoint && Entries(path).Count > 0)
        {
            throw new IOException("비어 있지 않은 폴더입니다");
        }

        Remove(path);
    }

    private void Remove(string path)
    {
        Assert.True(_items.Remove(path), $"없는 항목을 지웠습니다: {path}");
        Deleted.Add(path);
    }
}

/// <summary>다른 <see cref="IUninstallFiles"/>를 감싸고, 정한 파일 하나를 지우면 IOException을 낸다.</summary>
public sealed class FailingUninstallFiles : IUninstallFiles
{
    private readonly IUninstallFiles _inner;
    private readonly string _path;

    public FailingUninstallFiles(IUninstallFiles inner, string failingFile)
    {
        _inner = inner;
        _path = failingFile;
    }

    public IReadOnlyList<DataEntry> Entries(string directory) => _inner.Entries(directory);

    public void DeleteFile(string path)
    {
        if (string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException("사용 중입니다");
        }

        _inner.DeleteFile(path);
    }

    public void DeleteDirectory(string path) => _inner.DeleteDirectory(path);
}
