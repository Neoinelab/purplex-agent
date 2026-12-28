using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// LDAP 보호 시작 경로를 실제 조립 위에 Fake 포트만 바꿔 끼워 돌리는 도구. 조립 계약(Service.Bootstrap):
/// 호출하는 쪽이 <c>ExecutionEnvironment</c>·<c>AgentSettings</c>·<c>IAgentLog</c>·<c>TimeProvider</c>를 등록하고
/// <c>LdapChannelWiring.AddLdapChannels</c>와 <c>LdapProtectionWiring.AddLdapProtection(IServiceCollection)</c>를 부른 뒤,
/// 아래 포트를 다시 등록하면 <c>LdapProtectionRunner</c>(<c>Task RunAsync(CancellationToken)</c>)와 <c>AgentLifecycleService</c>를 컨테이너에서 얻을 수 있다.
/// 바꿔 끼우는 포트: IRuleWatcher, IUnloadSignal, IPipeStarter, IBackgroundWork, IInjectionPort, IInjectionAttempt, ICrashMarkerFile,
/// IFileProbe, ISymbolSource, InjectionPlan, IStartupRuleFiles, IApplyEffects, IUserSidRetryPublisher(실제로는 포털 조립이 등록)와 규칙 처리 포트들.
/// </summary>
public sealed class ProtectionHostRig : IDisposable
{
    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    private readonly Action<IServiceCollection>? _customize;

    /// <param name="isService">서비스 모드로 실행하는 호스트인지.</param>
    /// <param name="customize">컨테이너를 만들기 직전에 등록을 더하거나 덮는다(예: RPC-005 내장 필터 조립을 얹는 시험).</param>
    public ProtectionHostRig(bool isService = true, Action<IServiceCollection>? customize = null)
    {
        _customize = customize;
        _harness.IsService = isService;
        Log = new RecordingLog(Order);
        Offsets = new OrderedOffsets(Order, Rules);
        Files = new ScriptedStartupFiles("SYNTAX-file", "GOOD-bak") { Order = Order };
        Attempt = new FakeInjectionAttempt { Order = Order };
        Effects = new RecordingEffects(Order);
        Provider = Build();
    }

    public CallOrder Order { get; } = new();

    public ManualTimeProvider Clock { get; } = new();

    public ScriptedRules Rules { get; } = new();

    public OrderedOffsets Offsets { get; }

    public ScriptedStartupFiles Files { get; }

    public RecordingLog Log { get; }

    public RecordingEffects Effects { get; }

    public FakeInjectionAttempt Attempt { get; }

    public FakeRuleWatcher Watcher => (FakeRuleWatcher)Provider.GetRequiredService<IRuleWatcher>();

    public FakePipeStarter Pipe => (FakePipeStarter)Provider.GetRequiredService<IPipeStarter>();

    public FakeUnloadSignal Unload => (FakeUnloadSignal)Provider.GetRequiredService<IUnloadSignal>();

    public FakeInjectionPort Port => (FakeInjectionPort)Provider.GetRequiredService<IInjectionPort>();

    public FakeCrashMarkerFile Marker => (FakeCrashMarkerFile)Provider.GetRequiredService<ICrashMarkerFile>();

    public FakeSymbols Symbols => (FakeSymbols)Provider.GetRequiredService<ISymbolSource>();

    public CollectedEvents HostLog { get; } = new();

    public ServiceProvider Provider { get; }

    public LdapProtectionRunner Runner => Provider.GetRequiredService<LdapProtectionRunner>();

    public AgentLifecycleService Lifecycle => Provider.GetRequiredService<AgentLifecycleService>();

    public ProtectionWaiter Waiter => Provider.GetRequiredService<ProtectionWaiter>();

    public StatusReasons Reasons => Provider.GetRequiredService<StatusReasons>();

    public string? InjectionReason => Reasons.Get(StatusReasonSlot.Injection);

    /// <summary>작업이 끝날 때까지 가짜 시계를 1초씩 옮긴다. 가짜로 120초를 넘기면 포기한다.</summary>
    public void Finish(Task task)
    {
        for (var second = 0; second < 120 && !task.Wait(TimeSpan.FromMilliseconds(20)); second++)
        {
            Clock.Advance(TimeSpan.FromSeconds(1));
        }

        task.Wait(TimeSpan.FromSeconds(10));
    }

    public bool WaitUntilCalled(string call) => SpinWait.SpinUntil(() => Order.CountOf(call) > 0, TimeSpan.FromSeconds(10));

    public void Dispose()
    {
        Provider.Dispose();
        _harness.Dispose();
    }

    private ServiceProvider Build()
    {
        var environment = _harness.CreateEnvironment();
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        var settings = AgentSettingsFactory.Create(new Dictionary<string, string?> { ["Agent:ProtectionMode"] = "Ldap" }, context).Settings!;
        var services = new ServiceCollection();
        services.AddSingleton(environment);
        services.AddSingleton(settings);
        services.AddSingleton<IAgentLog>(Log);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<ILogger>(new LoggerConfiguration().WriteTo.Sink(HostLog).CreateLogger());
        services.AddSingleton(new LoadedSettings { Settings = settings, Errors = [], UnknownKeys = [] });
        services.AddSingleton(new HostStartSignal());
        LdapChannelWiring.AddLdapChannels(services, Offsets, new CountingEventTransport());
        LdapProtectionWiring.AddLdapProtection(services);
        ReplaceWithFakes(services);
        _customize?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private void ReplaceWithFakes(IServiceCollection services)
    {
        services.AddSingleton<IRuleDocumentValidator>(Rules);
        services.AddSingleton<IRuleNormalizer>(Rules);
        services.AddSingleton<ISidResolver>(Rules);
        services.AddSingleton<IHookConfigBuilder>(Rules);
        services.AddSingleton<IStartupRuleFiles>(Files);
        services.AddSingleton<IApplyEffects>(Effects);
        services.AddSingleton<IUserSidRetryPublisher>(new AcceptingSidRetryPublisher());
        services.AddSingleton<IRuleWatcher>(new FakeRuleWatcher(Order));
        services.AddSingleton<IUnloadSignal>(new FakeUnloadSignal(Order));
        services.AddSingleton<IPipeStarter>(new FakePipeStarter(Order));
        services.AddSingleton<IBackgroundWork>(new FakeBackgroundWork(Order));
        services.AddSingleton<IInjectionPort>(new FakeInjectionPort(Order));
        services.AddSingleton<IInjectionAttempt>(Attempt);
        services.AddSingleton<ILoadedBuildCheck>(new FakeBuildCheck { Order = Order });
        services.AddSingleton<ICrashMarkerFile>(FakeCrashMarkerFile.WithValue(null));
        services.AddSingleton<IFileProbe>(new FakeFileProbe());
        services.AddSingleton<ISymbolSource>(new FakeSymbols());
        services.AddSingleton(new InjectionPlan(@"C:\TestSystem\lsass.exe", @"C:\TestApp\purplex-ldap.dll"));
        services.AddSingleton<AgentLifecycleService>();
    }
}

/// <summary>함수 위치 포트 대역. 부른 것을 기록하고, <see cref="Block"/>이 있으면 풀릴 때까지 기다린다.</summary>
public sealed class OrderedOffsets : IHookOffsetsSource
{
    private readonly CallOrder _order;
    private readonly ScriptedRules _rules;

    public OrderedOffsets(CallOrder order, ScriptedRules rules)
    {
        _order = order;
        _rules = rules;
    }

    public ManualResetEventSlim? Block { get; set; }

    public HookOffsets? Find()
    {
        _order.Add("함수 위치 계산");
        Block?.Wait(TimeSpan.FromSeconds(30));
        return _rules.Find();
    }
}

/// <summary>공유 메모리 쓰기 대역(<see cref="IApplyEffects"/>). 쓴 것을 기록하고 모두 성공한다.</summary>
public sealed class RecordingEffects : IApplyEffects
{
    private readonly CallOrder _order;
    private readonly FakeApplyEffects _inner = new();

    public RecordingEffects(CallOrder order)
    {
        _order = order;
    }

    public int Writes => _inner.Writes.Count;

    public SharedRuleWriteResult WriteDocument(HookDocument document)
    {
        _order.Add("첫 문서 쓰기");
        return _inner.WriteDocument(document);
    }

    public RestoreFileResult RestoreRulesFile() => _inner.RestoreRulesFile();

    public void RecordApplied(AppliedRecord record) => _inner.RecordApplied(record);
}

/// <summary>SID 재시도 문서를 받는 쪽의 대역. 이 도구는 포털 조립을 부르지 않으므로 자리를 채우고 늘 성공으로 답한다.</summary>
public sealed class AcceptingSidRetryPublisher : IUserSidRetryPublisher
{
    public RulePublishOutcome Publish(RuleFileContent file, HookDocument document) => new(true, []);
}

/// <summary>로그 대역. 시작 때 규칙 거부 경고가 남는 순간을 호출 순서에 적는다.</summary>
public sealed class RecordingLog : IAgentLog
{
    private readonly CallOrder _order;
    private readonly ListAgentLog _lines = new();

    public RecordingLog(CallOrder order)
    {
        _order = order;
    }

    public IReadOnlyList<string> Infos => _lines.Infos;

    public IReadOnlyList<string> Warnings => _lines.Warnings;

    public IReadOnlyList<string> Errors => _lines.Errors;

    public void Information(string message) => ((IAgentLog)_lines).Information(message);

    public void Warning(string message)
    {
        if (message.StartsWith("시작 때 규칙 파일을 거부했습니다", StringComparison.Ordinal))
        {
            _order.Add("거부 오류 로그");
        }

        _lines.Warning(message);
    }

    public void Error(string message) => _lines.Error(message);

    public void Critical(string message) => _lines.Critical(message);
}

/// <summary>Serilog 로그 줄을 모으는 받는 곳.</summary>
public sealed class CollectedEvents : ILogEventSink
{
    private readonly object _gate = new();
    private readonly List<string> _messages = [];

    public IReadOnlyList<string> Messages
    {
        get
        {
            lock (_gate)
            {
                return [.. _messages];
            }
        }
    }

    public void Emit(LogEvent logEvent)
    {
        lock (_gate)
        {
            _messages.Add(logEvent.RenderMessage(CultureInfo.InvariantCulture));
        }
    }
}
