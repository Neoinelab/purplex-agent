using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>포털 로그 시험이 정하는 환경(PORTAL-003).</summary>
public sealed record LogRigOptions
{
    /// <summary>설정 LogLevel 값.</summary>
    public string Level { get; init; } = "Information";

    /// <summary>참이면 실제 AgentLogOpener로 로그 파일을 쓰고 수준 바꾸기도 그 로거에 건다. 아니면 로그는 메모리에만 모은다.</summary>
    public bool FileLogging { get; init; }

    public double DrivePercent { get; init; } = 50;

    public Exception? DriveFailure { get; init; }

    /// <summary>값이 있으면 이 임시 폴더를 쓰고 지우지 않는다(서비스를 다시 시작하는 시험).</summary>
    public TempFolder? Folder { get; init; }

    public CollectorPlan? Collector { get; init; }

    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    public string? Mode { get; init; }

    public bool IsService { get; init; } = true;
}

/// <summary>
/// 포털 시험 도구(<see cref="PortalRig"/>) 위에 임시 로그 폴더, 가짜 드라이브 사용률, 보내기 감시 연결자를 얹은 PORTAL-003 시험 도구.
/// 로그 폴더는 설정 LogPath가 가리키는 임시 폴더이고 파일은 시험이 직접 쓴다. FileLogging이면 에이전트도 그 폴더에 오늘 날짜 로그를 쓴다.
/// </summary>
public sealed class LogRig : IDisposable
{
    private readonly TempFolder _folder;
    private readonly bool _ownsFolder;
    private readonly CapturedConsole? _console;
    private readonly AgentLogSession? _session;

    public LogRig(LogRigOptions? options = null)
    {
        options ??= new LogRigOptions();
        _ownsFolder = options.Folder is null;
        _folder = options.Folder ?? new TempFolder();
        Directory.CreateDirectory(LogDirectory);
        Drive = new FakeLogDrive(options.DrivePercent) { Failure = options.DriveFailure };
        var settings = new Dictionary<string, string>(options.Settings) { ["LogPath"] = LogPath, ["LogLevel"] = options.Level };
        if (options.FileLogging)
        {
            _console = new CapturedConsole();
            _session = new AgentLogOpener(_console.Streams, TimeProvider.System).Open(LogPath, Enum.Parse<Purplex.Agent.Core.Settings.AgentLogLevel>(options.Level));
        }

        Rig = new PortalRig(new PortalRigOptions
        {
            Settings = settings,
            Mode = options.Mode ?? "Both",
            IsService = options.IsService,
            Customize = Register,
            ExtraSink = _session is null ? null : new LoggerSink(_session.Logger),
        });
        Hooks = new SendHookPortal(Rig.Portal);
        if (options.Collector is not null)
        {
            Rig.Collectors.Plan = options.Collector;
        }
    }

    public PortalRig Rig { get; }

    public FakeLogDrive Drive { get; }

    public SendHookPortal Hooks { get; }

    public TempFolder Folder => _folder;

    public string LogDirectory => _folder.PathOf("logs");

    public string LogPath => Path.Combine(LogDirectory, "agent-.log");

    /// <summary>에이전트가 오늘 쓰는 로그 파일 이름(FileLogging일 때).</summary>
    public static string TodayName => $"agent-{DateTime.Now:yyyyMMdd}.log";

    /// <summary>가장 최근 연결에서 에이전트가 보낸 메시지.</summary>
    public IReadOnlyList<string> Sent => Rig.Portal.Latest?.Sent ?? [];

    public string[] SentOfType(string messageType) => [.. Sent.Where(text => PortalProbe.Type(text) == messageType)];

    public Task StartConnectedAsync() => Rig.StartConnectedAsync();

    public void Send(string requestJson) => Rig.Portal.Latest!.Inject(requestJson);

    public bool WaitForSent(int count) => PortalRig.WaitUntil(() => Sent.Count >= count);

    public bool WaitForInfo(string text) => PortalRig.WaitUntil(() => Rig.Log.Infos.Contains(text));

    public bool WaitForWarning(string text) => PortalRig.WaitUntil(() => Rig.Log.Warnings.Contains(text));

    /// <summary>실시간 전송이 시작될 때까지(L305) 기다리고, 그 시계 타이머가 만들어질 틈을 준다.</summary>
    public bool WaitForLiveStart(string fileName, int lines)
    {
        var reached = WaitForInfo($"실시간 로그 전송을 시작합니다: {fileName} (최근 {lines}줄 보냄)");
        Thread.Sleep(80);
        return reached;
    }

    /// <summary>줄 수와 파일 이름을 모를 때, 어느 실시간 전송이든 시작됐는지(L305) 기다린다.</summary>
    public bool WaitForAnyLiveStart()
    {
        var reached = PortalRig.WaitUntil(() => Rig.Log.Infos.Any(text => text.StartsWith("실시간 로그 전송을 시작합니다", StringComparison.Ordinal)));
        Thread.Sleep(80);
        return reached;
    }

    public void AdvanceSeconds(double seconds) => Rig.AdvanceSeconds(seconds);

    public string WriteLog(string name, string text) => _folder.Write(Path.Combine("logs", name), text);

    public string WriteBytes(string name, byte[] bytes)
    {
        var path = _folder.PathOf(Path.Combine("logs", name));
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public string PathOfLog(string name) => _folder.PathOf(Path.Combine("logs", name));

    /// <summary>다른 프로그램이 쓰는 것처럼 열려 있어도 더할 수 있게 공유 모드로 연다.</summary>
    public void AppendLog(string name, byte[] bytes)
    {
        using var stream = new FileStream(PathOfLog(name), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        stream.Write(bytes);
    }

    public void AppendLog(string name, string text) => AppendLog(name, new System.Text.UTF8Encoding(false).GetBytes(text));

    /// <summary>오늘 로그 파일의 줄. 파일이 없으면 빈 배열.</summary>
    public string[] FileLines() => File.Exists(PathOfLog(TodayName)) ? LogFiles.LinesOf(PathOfLog(TodayName)) : [];

    /// <summary>에이전트 범주의 디버그 줄 하나를 만든다(포털이 heartbeat 응답을 보냄, L18). 시험 기록기에 보일 때까지 기다린다.</summary>
    public bool EmitAgentDebugLine()
    {
        const string Text = "포털 응답을 받았습니다: heartbeat";
        var before = Rig.Log.CountOf("DBG", Text);
        Send("""{"messageType":"heartbeat","data":{"result":"ok"}}""");
        return PortalRig.WaitUntil(() => Rig.Log.CountOf("DBG", Text) > before);
    }

    /// <summary>보낸 글자가 조각 응답이면 chunkIndex, 아니면 -1.</summary>
    public static int ChunkIndexOf(string sent)
    {
        if (PortalProbe.Type(sent) != "log_file_download")
        {
            return -1;
        }

        var payload = PortalProbe.Payload(sent);
        return payload.TryGetProperty("chunkData", out _) ? payload.GetProperty("chunkIndex").GetInt32() : -1;
    }

    /// <summary>지금까지 나간 log_file_download 조각 응답의 payload 글자(실패 응답은 뺀다).</summary>
    public string[] ChunkPayloads() => [.. Sent.Where(text => ChunkIndexOf(text) >= 0).Select(text => PortalProbe.Payload(text).GetRawText())];

    public static string Fixture(string name) => ContractSamples.ReadText("portal-ws/" + name);

    public void Dispose()
    {
        Rig.Dispose();
        _session?.Dispose();
        _console?.Dispose();
        if (_ownsFolder)
        {
            _folder.Dispose();
        }
    }

    private void Register(IServiceCollection services)
    {
        services.AddSingleton<ILogDriveUsage>(Drive);
        services.AddSingleton<IPortalConnector>(Hooks);
        if (_session is not null)
        {
            services.AddSingleton<ILogLevelControl>(_session.LevelControl);
            services.AddSingleton<IAgentLog>(new TeeAgentLog(_session.Logger, Rig.Log));
        }
    }
}
