using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>로그 정리 시험이 정하는 실행 환경.</summary>
public sealed record LogCleanupRigOptions
{
    public bool IsService { get; init; } = true;

    public string Account { get; init; } = "SYSTEM";

    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    /// <summary>값이 있으면 파일 저장소를 이것으로 바꾼다. 없으면 실제 저장소를 쓴다.</summary>
    public ILogFileStore? Store { get; init; }
}

/// <summary>
/// 실제 호스트 조립(<see cref="PortalRig"/>) 위에서 로그 정리 작업을 돌리는 도구(LOG-001 BR-28·BR-29). 가짜 시계는 2026-12-02T12:00:00Z에서 시작한다.
/// 기대하는 조립: 서비스 모드 호스트가 <see cref="ILogFileStore"/>와 <see cref="IFolderDriveUsage"/> 등록을 써서 시작 60초 뒤 첫 회차를 돈다.
/// 주 로그 폴더는 <c>&lt;ProgramData&gt;\logs</c>, 보낸 기록 폴더는 <c>&lt;ProgramData&gt;\sent-logs</c>이다.
/// </summary>
public sealed class LogCleanupRig : IDisposable
{
    public static readonly DateTimeOffset StartAt = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    public LogCleanupRig(LogCleanupRigOptions? options = null)
    {
        options ??= new LogCleanupRigOptions();
        Portal = new PortalRig(new PortalRigOptions
        {
            IsService = options.IsService,
            Account = options.Account,
            Settings = options.Settings,
            StartAt = StartAt,
            Customize = services =>
            {
                services.AddSingleton<IFolderDriveUsage>(Drive);
                if (options.Store is { } store)
                {
                    services.AddSingleton<ILogFileStore>(store);
                }
            },
        });
    }

    public PortalRig Portal { get; }

    public StartPathRig Host => Portal.Host;

    public ManualTimeProvider Clock => Portal.Clock;

    public ScriptedFolderDrive Drive { get; } = new(50);

    public string LogsFolder => Path.Combine(Host.ProgramData, "logs");

    public string SentFolder => Path.Combine(Host.ProgramData, "sent-logs");

    public static string Write(string folder, string relative, string content, DateTime? modifiedUtc = null)
    {
        var path = Path.Combine(folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        if (modifiedUtc is { } stamp)
        {
            File.SetLastWriteTimeUtc(path, stamp);
        }

        return path;
    }

    /// <summary>호스트를 시작하고, 정리 작업이 첫 대기 시간(60초)을 걸어 둘 때까지 잠깐 기다린다.</summary>
    public async Task StartAsync()
    {
        await Portal.StartAsync();
        SpinWait.SpinUntil(() => Clock.HasTimerDueIn(TimeSpan.FromSeconds(60)), TimeSpan.FromSeconds(2));
    }

    /// <summary>가짜 시계를 1초씩 옮긴다. 정리 작업의 타이머가 곧 깨어날 때는 작업이 다음 대기를 걸 때까지 기다린다.</summary>
    public void AdvanceSeconds(int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            var firing = Clock.HasTimerDueIn(TimeSpan.FromSeconds(1));
            Clock.Advance(TimeSpan.FromSeconds(1));
            if (firing)
            {
                Thread.Sleep(10);
            }
        }
    }

    public static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));

    public void Dispose() => Portal.Dispose();
}

/// <summary>실제 저장소를 감싸 시험이 막거나 실패시키는 저장소. 막힌 호출은 시험이 풀거나 Dispose에서 풀린다.</summary>
public sealed class WrappedLogFileStore : ILogFileStore, IDisposable
{
    private readonly ILogFileStore _inner;
    private readonly object _gate = new();
    private readonly List<(DateTimeOffset Start, DateTimeOffset End)> _sentListSpans = [];
    private Exception? _firstListFailure;
    private string? _failFirstRemoveName;
    private StoreResult? _failFirstRemoveResult;

    public WrappedLogFileStore(ILogFileStore inner)
    {
        _inner = inner;
    }

    /// <summary>값이 있으면 이 시계로 보낸 기록 폴더 목록 읽기를 <see cref="SentListDelay"/>만큼 붙잡는다(회차가 걸리는 시간 흉내).</summary>
    public TimeProvider? Clock { get; set; }

    public TimeSpan SentListDelay { get; init; }

    /// <summary>목록 읽기가 풀릴 때까지 막힌다.</summary>
    public ManualResetEventSlim? ListGate { get; init; }

    /// <summary>지우기가 풀릴 때까지 막힌다. 멈춤 알림에는 답하지 않는다.</summary>
    public ManualResetEventSlim? RemoveGate { get; init; }

    public ManualResetEventSlim ListEntered { get; } = new(false);

    public ManualResetEventSlim RemoveEntered { get; } = new(false);

    public IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> SentListSpans
    {
        get { lock (_gate) { return [.. _sentListSpans]; } }
    }

    public void FailFirstList(Exception failure) => _firstListFailure = failure;

    public void FailFirstRemove(string name, StoreResult result)
    {
        _failFirstRemoveName = name;
        _failFirstRemoveResult = result;
    }

    public IReadOnlyList<RetentionFileInfo> List(string folder)
    {
        ListEntered.Set();
        ListGate?.Wait();
        if (Interlocked.Exchange(ref _firstListFailure, null) is { } failure)
        {
            throw failure;
        }

        if (Clock is null || !folder.EndsWith("sent-logs", StringComparison.OrdinalIgnoreCase))
        {
            return _inner.List(folder);
        }

        var start = Clock.GetUtcNow();
        Task.Delay(SentListDelay, Clock).Wait();
        var files = _inner.List(folder);
        lock (_gate)
        {
            _sentListSpans.Add((start, Clock.GetUtcNow()));
        }

        return files;
    }

    public StoreResult Compress(string path, CancellationToken stop) => _inner.Compress(path, stop);

    public StoreResult Remove(string path)
    {
        RemoveEntered.Set();
        RemoveGate?.Wait();
        if (_failFirstRemoveResult is { } result && Path.GetFileName(path) == _failFirstRemoveName)
        {
            _failFirstRemoveResult = null;
            return result;
        }

        return _inner.Remove(path);
    }

    public void Dispose()
    {
        ListGate?.Set();
        RemoveGate?.Set();
    }
}
