using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Serilog;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 실제 <c>AgentHostFactory</c>로 호스트를 만들고 OS 경계(공유 메모리 쓰기, 파이프, 함수 위치, 주입, 파일 감시, 전송 창구, 시계)만 Fake로 바꾼다.
/// 계약: <c>new AgentHostFactory(ExecutionEnvironment, HostStartSignal, Action&lt;IServiceCollection&gt;? overrides)</c>의 세 번째 인자는 모든 등록이 끝난 뒤 호출되어 뒤의 등록이 이긴다.
/// 이 도구가 기대하는 조립(RPC-004): 키 <c>RpcChannelWiring.ServiceKey</c>의 <c>IRuleWatcher</c>·<c>IBackgroundWork</c>, <c>IRpcPipeStarter</c>, <c>ISharedConsumer</c>,
/// 컨테이너에서 얻는 <c>RpcRuleApplier</c>·<c>RpcStartupSelector</c>, 키 <c>ServiceKey</c>의 <c>RuleChangeProcessor</c>, <c>RpcProtectionHost</c>.
/// </summary>
public sealed partial class StartPathRig : IDisposable
{
    public const string RpcKey = RpcChannelWiring.ServiceKey;

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();
    private readonly RigOptions _options;
    private readonly RpcFilesScript _filesScript = new();
    private ILogger? _logger;
    private IHost? _host;
    private bool _stopped;

    public StartPathRig(RigOptions options)
    {
        _options = options;
        Log = new RigLog(Order);
        Rules = new ScriptedRules();
        Offsets = new RigOffsets(Order, Rules);
        LdapEffects = new RecordingEffects(Order);
        RpcWriter = new FakeRpcWriter(Order);
        RpcPipe = new FakeRpcPipe(Order);
        Consumer = new FakeConsumer(Order);
        Attempt = new FakeInjectionAttempt { Order = Order };
        Transport = new FakeEventTransport
        {
            OnFirstCall = options.BlockFirstSend ? FakeEventTransport.FirstCallBehavior.BlockUntilUnblocked : FakeEventTransport.FirstCallBehavior.Succeed,
        };
        LdapWatch = new FakeRuleWatch(Order, "LDAP 감시 시작", () => _host?.Services.GetService<RuleChangeProcessor>());
        RpcWatch = new FakeRuleWatch(Order, "RPC 감시 시작", () => _host?.Services.GetKeyedService<RuleChangeProcessor>(RpcKey));
    }

    public CallOrder Order { get; } = new();

    public ManualTimeProvider Clock { get; } = new();

    public HostStartSignal Signal { get; } = new();

    public RigLog Log { get; }

    public ScriptedRules Rules { get; }

    public RigOffsets Offsets { get; }

    public RecordingEffects LdapEffects { get; }

    public FakeRpcWriter RpcWriter { get; }

    public FakeRpcPipe RpcPipe { get; }

    public FakeConsumer Consumer { get; }

    public FakeInjectionAttempt Attempt { get; }

    public FakeEventTransport Transport { get; }

    public FakeRuleWatch LdapWatch { get; }

    public FakeRuleWatch RpcWatch { get; }

    /// <summary>Windows 내장 RPC 필터의 OS 경계 Fake(필터 엔진, 감사 정책, 파일 감시).</summary>
    public PlatformFilterFakes PlatformFilters { get; } = new();

    /// <summary>이전 버전의 내장 필터 파일 자리. 에이전트는 이 파일을 읽지도 바꾸지도 않는다(RPC-006 BR-20).</summary>
    public string LegacyPlatformFiltersPath => Path.Combine(_harness.ProgramDataDirectory, "rules", "rpc-platform-filters.json");

    public string RpcRulesPath => Path.Combine(_harness.ProgramDataDirectory, "rules", "rpc-rules.json");

    public string LdapRulesPath => Path.Combine(_harness.ProgramDataDirectory, "rules", "ldap-rules.json");

    public string ProgramData => _harness.ProgramDataDirectory;

    public string? RpcReadFailure
    {
        get => _filesScript.ReadFailure;
        set => _filesScript.ReadFailure = value;
    }

    public IHost Host => _host ?? throw new InvalidOperationException("Build()를 먼저 부르세요");

    public StatusReasons? Reasons => Host.Services.GetService<StatusReasons>();

    public bool LdapAllowed => _options.IsService && IsSystem && _options.Mode is "Ldap" or "Both";

    public bool RpcAllowed => _options.IsService && IsSystem && _options.Mode is "Rpc" or "Both";

    private bool IsSystem => string.Equals(_options.Account, "SYSTEM", StringComparison.OrdinalIgnoreCase);

    public string? Reason(StatusReasonSlot slot) => Reasons?.Get(slot);

    public static void WriteFile(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public void Build()
    {
        _harness.IsService = _options.IsService;
        _harness.AccountName = _options.Account;
        _harness.EnvironmentVariables["PURPLEX_Agent__ProtectionMode"] = _options.Mode;
        _harness.EnvironmentVariables["PURPLEX_Agent__RpcInjectionProbeIntervalSec"] = _options.ProbeIntervalSec.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var (key, value) in _options.Settings)
        {
            _harness.EnvironmentVariables["PURPLEX_Agent__" + key] = value;
        }

        var environment = _harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        _logger = CreateLogger();
        _host = new AgentHostFactory(environment, Signal, ApplyFakes).Build(loaded, _logger);
    }

    public async Task StartAsync()
    {
        if (_host is null)
        {
            Build();
        }

        await Host.StartAsync();
    }

    /// <summary>멈추라는 요청을 하고, 끝날 때까지 가짜 시계를 1초씩 옮긴다. 옮긴 가짜 초를 돌려준다.</summary>
    public int StopAndMeasure() => FinishStop(BeginStop());

    /// <summary>멈추라는 요청만 하고 기다리지 않는다. 가짜 시계도 옮기지 않는다.</summary>
    public Task BeginStop()
    {
        _stopped = true;
        return Host.StopAsync(CancellationToken.None);
    }

    /// <summary><see cref="BeginStop"/>의 멈춤이 끝날 때까지 가짜 시계를 1초씩 옮긴다. 옮긴 가짜 초를 돌려준다.</summary>
    public int FinishStop(Task stop)
    {
        var seconds = 0;
        while (!stop.Wait(TimeSpan.FromMilliseconds(20)) && seconds < 120)
        {
            Clock.Advance(TimeSpan.FromSeconds(1));
            seconds++;
        }

        stop.Wait(TimeSpan.FromSeconds(10));
        return seconds;
    }

    public static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));

    /// <summary>켜진 시작 경로가 모두 끝나기를 기다린다. 끝은 LDAP이 "주입 시도", RPC가 주기 처리 시작(또는 시작 경로 오류 로그)이다.</summary>
    public bool WaitForPaths(int timers = 0)
    {
        var ldap = !LdapAllowed || WaitUntil(() => Order.CountOf("주입 시도") > 0 || HasError("LDAP 보호 시작 중 오류가 났습니다"));
        return ldap && (!RpcAllowed || WaitForRpcPath(timers));
    }

    /// <summary>실제 주기 처리를 돌리는 시험은 가짜 시계에 타이머가 <paramref name="timers"/>개 이상 생길 때까지 기다린다.</summary>
    public bool WaitForRpcPath(int timers = 0)
    {
        var reached = WaitUntil(() => Order.CountOf("RPC 주기 처리 시작") > 0 || HasError("RPC 보호 시작 중 오류가 났습니다")
            || (timers > 0 && Order.CountOf("RPC 파이프 시작") > 0 && Clock.ActiveTimerCount >= timers));
        Thread.Sleep(50);
        return reached;
    }

    public bool WaitForLdapPath(int timers = 0)
    {
        var reached = WaitUntil(() => Order.CountOf("주입 시도") > 0 && (timers == 0 || Clock.ActiveTimerCount >= timers));
        Thread.Sleep(50);
        return reached;
    }

    public void Tick(int milliseconds) => Clock.Advance(TimeSpan.FromMilliseconds(milliseconds));

    public void SendRpcLine(byte[] line, uint connectionProcessId) =>
        Host.Services.GetRequiredService<IRpcConnectionSource>().OpenConnection(connectionProcessId).Accept(line);

    public T Get<T>()
        where T : notnull => Host.Services.GetRequiredService<T>();

    public bool HasError(string startsWith) => Log.Errors.Any(line => line.StartsWith(startsWith, StringComparison.Ordinal));

    public void Dispose()
    {
        Offsets.Block?.Set();
        LdapWatch.Block?.Set();
        RpcWatch.Block?.Set();
        if (_host is not null)
        {
            if (!_stopped)
            {
                try
                {
                    StopAndMeasure();
                }
                catch (Exception exception) when (exception is AggregateException or TimeoutException or OperationCanceledException)
                {
                    // 정리 중 멈춤 실패는 시험 결과를 바꾸지 않는다.
                }
            }

            _host.Dispose();
        }

        (_logger as IDisposable)?.Dispose();
        _harness.Dispose();
    }

    private Serilog.Core.Logger CreateLogger()
    {
        var configuration = new LoggerConfiguration().WriteTo.Sink(new RigSink(Log));
        return _options.ExtraSink is null ? configuration.CreateLogger() : configuration.MinimumLevel.Verbose().WriteTo.Sink(_options.ExtraSink).CreateLogger();
    }

    private void ApplyFakes(IServiceCollection services)
    {
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IAgentLog>(Log);
        services.AddSingleton<IEventTransport>(Transport);
        if (!_options.RealRules)
        {
            AddRuleFakes(services);
        }
        else
        {
            PermissiveRules.Register(services, _harness.ApplicationDirectory);
        }

        PlatformFilters.Register(services);
        AddLdapFakes(services);
        AddRpcFakes(services);
        if (!_options.RealLoops)
        {
            services.AddSingleton<IBackgroundWork>(new FakePeriodic(Order, "LDAP"));
            services.AddKeyedSingleton<IBackgroundWork>(RpcKey, new FakePeriodic(Order, "RPC"));
            services.AddSingleton<ISharedConsumer>(Consumer);
        }

        if (_options.Customize is null)
        {
            RemovePortalHostedServices(services);
        }

        _options.Customize?.Invoke(services);
    }

    // 포털과 무관한 호스트 시험이 실제 네트워크와 포털의 타이머·호출 순서에 흔들리지 않게 포털 백그라운드 서비스를 뺀다.
    private static void RemovePortalHostedServices(IServiceCollection services)
    {
        var portalTypes = new[] { typeof(Purplex.Agent.Service.Portal.PortalPreparation), typeof(Purplex.Agent.Service.Portal.PortalConnectionService) };
        var targets = services
            .Where(d => d.ServiceType == typeof(IHostedService)
                && d.ImplementationFactory is { } factory
                && factory.GetType().GenericTypeArguments is [_, var made]
                && portalTypes.Contains(made))
            .ToList();
        foreach (var descriptor in targets)
        {
            services.Remove(descriptor);
        }
    }

    private void AddRuleFakes(IServiceCollection services)
    {
        services.AddSingleton<IRuleDocumentValidator>(Rules);
        services.AddSingleton<IRuleNormalizer>(Rules);
        services.AddSingleton<ISidResolver>(Rules);
        services.AddSingleton<IHookConfigBuilder>(Rules);
    }

    private void AddLdapFakes(IServiceCollection services)
    {
        services.AddSingleton<IHookOffsetsSource>(Offsets);
        services.AddSingleton<IApplyEffects>(LdapEffects);
        services.AddSingleton<IRuleWatcher>(LdapWatch);
        services.AddSingleton<IUnloadSignal>(new FakeUnloadSignal(Order));
        services.AddSingleton<IPipeStarter>(new FakeLdapPipe(Order));
        services.AddSingleton<IInjectionPort>(new FakeInjectionPort(Order));
        services.AddSingleton<IInjectionAttempt>(_options.InjectionAttempt ?? Attempt);
        services.AddSingleton<ILoadedBuildCheck>(new FakeBuildCheck());
        services.AddSingleton<ICrashMarkerFile>(FakeCrashMarkerFile.WithValue(null));
        services.AddSingleton<IFileProbe>(new FakeFileProbe());
        services.AddSingleton<ISymbolSource>(new FakeSymbols());
        services.AddSingleton(new InjectionPlan(@"C:\TestSystem\lsass.exe", @"C:\TestApp\purplex-ldap.dll"));
    }

}
