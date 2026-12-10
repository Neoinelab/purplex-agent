using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Uninstall;
using Purplex.Agent.Infrastructure.InstallSetup;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 정리 명령을 임시 폴더에서 돌리는 도구(INS-003 4장). 파일은 실제 어댑터를 쓰고, 계정·서비스·신호·LSASS·필터·레지스트리·이벤트 로그와
/// 폴더 소유자는 가짜다. 시간은 가짜 시계로만 흐른다. Integration.Tests도 이 파일을 링크해서 쓴다.
/// </summary>
public sealed class UninstallRig : IDisposable
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(500);
    private readonly TempFolder _folder = new();

    public UninstallRig()
    {
        Paths = new SetupPaths
        {
            ProgramDataDirectory = _folder.CreateDirectory("data"),
            InstallDirectory = _folder.CreateDirectory("app"),
            SymbolCacheDirectory = _folder.PathOf("symbols"),
        };
        Modules = new FakeLsassModules(Clock);
        Security = new FakeSetupSecurity { RealFolders = true };
        SetupFiles = new SetupFileSystem(Security);
        Entries = new UninstallFileSystem();
    }

    public SetupPaths Paths { get; }

    public ManualTimeProvider Clock { get; } = new();

    public FakeRunningAccount Account { get; } = new();

    public FakeAgentServiceProbe Service { get; } = new();

    public FakeUnloadTrigger Unload { get; } = new();

    public FakeLsassModules Modules { get; }

    public ScriptedFilterRemoval Filters { get; } = new();

    public FakeInstallSettings Settings { get; } = new();

    public FakeEventSources EventSources { get; } = new();

    /// <summary>폴더 상태 포트. 시험이 메모리 나무로 바꿀 수 있다.</summary>
    public ISetupSecurity Security { get; set; }

    public ISetupFiles SetupFiles { get; set; }

    public IUninstallFiles Entries { get; set; }

    public string Data => Paths.ProgramDataDirectory;

    public string MarkerPath => DataPath("uninstall-pending.flag");

    public string LogPath => DataPath("uninstall.log");

    public string LdapDllPath => Path.Combine(Paths.InstallDirectory, "purplex-ldap.dll");

    public string DataPath(string relative) => Path.Combine(Data, relative);

    public string OutsidePath(string relative) => _folder.PathOf(relative);

    public void WriteData(string relative, string content = "x") => _folder.Write(Path.Combine("data", relative), content);

    /// <summary>데이터 폴더에 남은 항목의 상대 경로를 이름 순서로 돌려준다.</summary>
    public IReadOnlyList<string> Remaining() => !Directory.Exists(Data) ? [] : Directory.EnumerateFileSystemEntries(Data, "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(Data, path))
        .Order(StringComparer.Ordinal)
        .ToList();

    public UninstallPorts Ports() => new()
    {
        Account = Account,
        Data = new UninstallDataPorts { Security = Security, Files = SetupFiles, Entries = Entries },
        Machine = new UninstallMachinePorts { Service = Service, Settings = Settings, EventSources = EventSources },
        Protection = new UninstallProtectionPorts { Unload = Unload, Modules = Modules, Filters = Filters },
    };

    /// <summary><c>uninstall</c> 뒤의 인수로 명령을 돌린다. 기다림이 있으면 가짜 시계를 500밀리초씩 옮긴다.</summary>
    public Task<UninstallOutcome> RunAsync(params string[] arguments) =>
        DriveAsync(new UninstallRunner(Paths, Ports(), Clock).RunAsync(arguments, CancellationToken.None), Clock);

    public Task<UninstallOutcome> CleanupAsync(string keepData = "") => RunAsync("cleanup", "KEEP_DATA=" + keepData);

    /// <summary>작업이 끝날 때까지, 500밀리초 타이머가 등록되기를 기다렸다가 그만큼 시계를 옮긴다.</summary>
    public static async Task<T> DriveAsync<T>(Task<T> running, ManualTimeProvider clock)
    {
        for (var tick = 0; tick < 200 && !running.IsCompleted; tick++)
        {
            SpinWait.SpinUntil(() => running.IsCompleted || clock.HasTimerDueIn(Tick), TimeSpan.FromSeconds(2));
            if (!running.IsCompleted)
            {
                clock.Advance(Tick);
            }
        }

        return await running.WaitAsync(TimeSpan.FromSeconds(10));
    }

    public void Dispose()
    {
        // 시험이 남긴 읽기 전용 특성 때문에 임시 폴더가 남지 않게 푼다. 연결 지점은 따라가지 않는다.
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var file in Directory.EnumerateFiles(_folder.Root, "*", options))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        _folder.Dispose();
    }
}
