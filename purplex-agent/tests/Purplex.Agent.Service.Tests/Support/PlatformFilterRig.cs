using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>SID 조회가 필요 없는 문서용. 비어 있는 표를 돌려준다.</summary>
public sealed class EmptySidResolver : ISidResolver
{
    public IReadOnlyDictionary<string, string> Resolve(IReadOnlyList<RuleLookup> lookups) => new Dictionary<string, string>();
}

/// <summary>
/// Windows 내장 RPC 필터 서비스를 실제 Core·실제 purplex-rules.dll 위에 조립하고 Windows 필터 엔진·감사 정책·파일 감시만 Fake로 바꾼 도구(RPC-005 feature 시험용).
/// 조립 계약(Service.Bootstrap): 호출하는 쪽이 ExecutionEnvironment·AgentSettings·IAgentLog·TimeProvider·StatusReasons·IRuleDocumentValidator·IRuleNormalizer·ISidResolver를
/// 등록한 뒤 <c>PlatformFilterWiring.AddPlatformFilters(IServiceCollection)</c>를 부르면 <c>PlatformFilterService</c>(IHostedService)와
/// <c>PlatformFilterChangeProcessor</c>를 컨테이너에서 얻는다. 바꿔 끼우는 포트: IPlatformFilterEngine, IAuditPolicyReader, IPlatformFilterWatcher.
/// </summary>
public sealed class PlatformFilterRig : IDisposable
{
    /// <summary>시험 파일의 수정 시각. 규칙 기본 갱신 시각이 되어 b3.json의 정규화 결과가 b3.canonical.json과 같아진다.</summary>
    public static readonly DateTimeOffset FileTime = new(2026, 11, 4, 0, 0, 0, TimeSpan.Zero);

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();
    private NativeRuleDocumentValidator? _validator;

    public PlatformFilterRig(ProtectionMode mode = ProtectionMode.Both, bool isService = true, string account = "SYSTEM")
    {
        Mode = mode;
        _harness.IsService = isService;
        _harness.AccountName = account;
        Provider = Build();
    }

    private PlatformFilterRig()
    {
        Mode = ProtectionMode.Both;
        _harness.IsService = true;
    }

    public ProtectionMode Mode { get; }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public FakePlatformFilterEngine Engine { get; } = new();

    public FakeAuditPolicyReader Audit { get; } = new();

    public FakePlatformFilterWatcher Watcher { get; } = new();

    public IServiceProvider? Provider { get; private set; }

    public string FilePath => _harness.Workspace.PathOf(Path.Combine("rules", "rpc-platform-filters.json"));

    public string ProgramDataDirectory => _harness.ProgramDataDirectory;

    public StatusReasons Reasons => Provider!.GetRequiredService<StatusReasons>();

    public string? PlatformReason => Reasons.Get(StatusReasonSlot.PlatformFilters);

    public PlatformFilterService Service => Provider!.GetRequiredService<PlatformFilterService>();

    public PlatformFilterChangeProcessor Processor => Provider!.GetRequiredService<PlatformFilterChangeProcessor>();

    /// <summary>다른 컨테이너(예: LDAP 보호 시작 경로 조립) 위에 얹어 쓰는 조립 도구. 컨테이너가 만들어지면 <see cref="Attach"/>로 알린다.</summary>
    public static PlatformFilterRig Detached() => new();

    public static byte[] B3Bytes() => File.ReadAllBytes(ContractSamples.PathOf("rules/appendix-b/b3.json"));

    /// <summary>b3.canonical.json의 바이트(끝 줄바꿈 없음). 정규화 문서 그대로다.</summary>
    public static byte[] B3CanonicalBytes() => new System.Text.UTF8Encoding(false).GetBytes(ContractSamples.ReadText("rules/appendix-b/b3.canonical.json"));

    public static string B3Hash() => ContractSamples.ReadText("rules/appendix-b/b3.hash");

    /// <summary>b3 문서를 적용했을 때 Windows에 생기는 필터 여섯 개의 줄(판정 필터 셋, 기록 필터 셋). spec.md 4.5절 예와 같다.</summary>
    public static IReadOnlyList<string> B3Lines { get; } =
    [
        "allow 3 uuid=338cd001-2244-31f1-aaaa-900038001003 ip=10.0.70.5 | 원격 레지스트리 허용 - 관리 서버",
        "block 2 uuid=df1941c5-fe89-4e79-bf10-463657acf44d protocol=remote | EFSRPC 원격 호출 차단",
        "block 1 uuid=338cd001-2244-31f1-aaaa-900038001003 protocol=ncacn_ip_tcp | 원격 레지스트리 차단 - TCP",
        "audit 3 uuid=338cd001-2244-31f1-aaaa-900038001003 ip=10.0.70.5 | 원격 레지스트리 허용 - 관리 서버",
        "audit 2 uuid=df1941c5-fe89-4e79-bf10-463657acf44d protocol=remote | EFSRPC 원격 호출 차단",
        "audit 1 uuid=338cd001-2244-31f1-aaaa-900038001003 protocol=ncacn_ip_tcp | 원격 레지스트리 차단 - TCP",
    ];

    /// <summary>b3 필터 묶음이 이미 Windows에 있는 상태로 만든다.</summary>
    public PlatformFilterRig WithB3Installed()
    {
        Engine.WithOwn(PlatformFilterPlanner.Create(PlatformFilterRig.B3CanonicalBytes(), windowsAcceptsOpnum: true));
        return this;
    }

    public void Attach(IServiceProvider provider) => Provider = provider;

    /// <summary>필요한 등록을 모두 한다. 앞서 등록된 같은 종류는 이 등록이 덮는다.</summary>
    public void Register(IServiceCollection services)
    {
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        var values = new Dictionary<string, string?>
        {
            [SettingKeys.Prefix + SettingKeys.ProtectionMode] = Mode.ToString(),
            [SettingKeys.Prefix + SettingKeys.RpcPlatformFiltersPath] = FilePath,
        };
        _validator = new NativeRuleDocumentValidator(_harness.ApplicationDirectory);
        services.AddSingleton(_harness.CreateEnvironment());
        services.AddSingleton(AgentSettingsFactory.Create(values, context).Settings!);
        services.AddSingleton<IAgentLog>(Log);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<StatusReasons>();
        services.AddSingleton<IRuleDocumentValidator>(_validator);
        services.AddSingleton<IRuleNormalizer>(_validator);
        services.AddSingleton<ISidResolver, EmptySidResolver>();
        services.AddSingleton<RuleNormalizationPipeline>();
        PlatformFilterWiring.AddPlatformFilters(services);
        services.AddSingleton<IPlatformFilterEngine>(Engine);
        services.AddSingleton<IAuditPolicyReader>(Audit);
        services.AddSingleton<IPlatformFilterWatcher>(Watcher);
    }

    /// <summary>파일 글자를 같은 DLL·같은 갱신 시각(<see cref="FileTime"/>)으로 정규화했을 때의 해시 글자(16자리 소문자 16진수).</summary>
    public string HashOf(string text)
    {
        var normalized = _validator!.Normalize(
            new System.Text.UTF8Encoding(false).GetBytes(text),
            RuleKind.RpcPlatformFilterSet,
            new RuleNormalizationContext(FileTime, new Dictionary<string, string>()));
        return normalized.Hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }

    public void WriteFile(string text) => WriteBytes(new System.Text.UTF8Encoding(false).GetBytes(text));

    public void WriteBytes(byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllBytes(FilePath, bytes);
        File.SetLastWriteTimeUtc(FilePath, FileTime.UtcDateTime);
    }

    /// <summary>운영자가 저장한 것처럼 파일을 쓰고 감시 알림을 보낸다.</summary>
    public void Save(string text)
    {
        WriteFile(text);
        Watcher.Raise();
    }

    public void SaveB3()
    {
        WriteBytes(B3Bytes());
        Watcher.Raise();
    }

    public void Delete()
    {
        File.Delete(FilePath);
        Watcher.Raise();
    }

    /// <summary>시험 시계를 옮기고 처리기를 한 번 부른다. 배경 반복이 알림을 먼저 가져갔어도 그 처리가 끝날 때까지 기다린다.</summary>
    public void Advance(TimeSpan amount)
    {
        Clock.Advance(amount);
        Processor.Poll();
        WaitUntilIdle();
    }

    /// <summary>마지막 알림에서 500ms가 지난 것으로 보고 처리가 끝날 때까지 기다린다.</summary>
    public void Settle() => Advance(TimeSpan.FromMilliseconds(500));

    public void WaitUntilIdle() =>
        Assert.True(SpinWait.SpinUntil(() => !Processor.IsProcessing, TimeSpan.FromSeconds(30)), "처리가 끝나지 않았습니다");

    /// <summary>호스트 시작과 시작 때 처리의 완료 신호(<c>PlatformFilterService.StartupCompleted</c>)를 모두 기다린다(RPC-005 BR-23).</summary>
    public async Task StartAsync()
    {
        await Service.StartAsync(CancellationToken.None);
        await Service.StartupCompleted.WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>호스트 시작만 부른다. 시작 때 처리가 끝나기를 기다리지 않는다.</summary>
    public Task BeginStartAsync() => Service.StartAsync(CancellationToken.None);

    public Task StopAsync() => Service.StopAsync(CancellationToken.None);

    public void Dispose()
    {
        (Provider as IDisposable)?.Dispose();
        _validator?.Dispose();
        _harness.Dispose();
    }

    private ServiceProvider Build()
    {
        var services = new ServiceCollection();
        Register(services);
        return services.BuildServiceProvider();
    }
}
