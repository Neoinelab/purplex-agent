using System.IO.MemoryMappedFiles;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;
using Serilog;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 3a의 RPC 구성 요소는 호스트 시작 경로를 바꾸지 않고 준비된다. 대체: 함수 위치 포트와 전송 창구(LDAP 때와 같음), 환경(주입).
/// 등록 함수 <c>RpcChannelWiring.AddRpcChannels(IServiceCollection)</c>(Service/Bootstrap)가 계약이다. <c>LdapChannelWiring.AddLdapChannels</c> 다음에 부른다.
/// </summary>
public sealed class RpcChannelWiringFeature : IDisposable
{
    private const string RpcMemoryName = @"Global\PurplexRpcRules";
    private const string RpcSignalName = @"Global\PurplexRpcRulesChanged";
    private const string RpcPipeName = @"\\.\pipe\PurplexRpcEvents";

    private const string RpcGatedFlowHash = "00c1a2b3d4e5f607";

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    // Scenario: RPC-001/S-57 서비스 모드가 아닌 호스트와 등록 함수는 RPC 통로 객체를 만들지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-57")]
    public async Task DefaultHost_StartAndStop_CreatesNoRpcObjects()
    {
        // Given
        Assert.False(File.Exists(RpcPipeName), "개발 PC에 이미 RPC 운영 파이프가 있습니다");
        // When
        var exitCode = await _harness.RunHostUntilStoppedAsync();
        // Then
        Assert.Equal(0, exitCode);
        Assert.Throws<FileNotFoundException>(() => MemoryMappedFile.OpenExisting(RpcMemoryName));
        Assert.Throws<WaitHandleCannotBeOpenedException>(() => EventWaitHandle.OpenExisting(RpcSignalName));
        Assert.False(File.Exists(RpcPipeName));
    }

    // Scenario: RPC-001/S-57 서비스 모드가 아닌 호스트와 등록 함수는 RPC 통로 객체를 만들지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-57")]
    public void RegistrationFunction_BuildsContainerWithRpcComponentsAndCreatesNoObjects()
    {
        // Given
        var services = GivenLdapChannelsRegistered();
        // When
        using var provider = WhenRpcChannelsAreRegistered(services);
        // Then
        Assert.NotNull(provider.GetRequiredService<RpcRuleApplier>());
        Assert.NotNull(provider.GetRequiredService<RpcApplyTracker>());
        Assert.NotNull(provider.GetRequiredService<RpcStartupSelector>());
        Assert.NotNull(provider.GetRequiredService<RpcEventProducer>());
        Assert.Throws<FileNotFoundException>(() => MemoryMappedFile.OpenExisting(RpcMemoryName));
        Assert.False(File.Exists(RpcPipeName));
    }

    // Scenario: RPC-001/S-79 RPC 조립은 LDAP와 상태 있는 객체를 따로 쓰고 RPC 경로의 로그는 모두 같은 하나의 빈도 제한을 거친다
    [Fact]
    [Trait("Scenario", "RPC-001/S-79")]
    public void RegistrationFunction_RpcStatefulComponents_AreNotTheLdapInstances()
    {
        // Given
        var services = GivenLdapChannelsRegistered();
        // When
        using var provider = WhenRpcChannelsAreRegistered(services);
        // Then
        var key = RpcChannelWiring.ServiceKey;
        Assert.NotSame(provider.GetRequiredService<EventThrottle>(), provider.GetRequiredKeyedService<EventThrottle>(key));
        Assert.NotSame(provider.GetRequiredService<RuntimeCounters>(), provider.GetRequiredKeyedService<RuntimeCounters>(key));
        Assert.NotSame(provider.GetRequiredService<RulesetHashWatch>(), provider.GetRequiredKeyedService<RulesetHashWatch>(key));
        Assert.NotSame(provider.GetRequiredService<RuleFileStore>(), provider.GetRequiredKeyedService<RuleFileStore>(key));
        Assert.NotSame(provider.GetRequiredService<RuleFileBaseline>(), provider.GetRequiredKeyedService<RuleFileBaseline>(key));
        Assert.NotSame(provider.GetRequiredService<LazySharedRuleWriter>(), provider.GetRequiredKeyedService<LazySharedRuleWriter>(key));
        Assert.NotSame(provider.GetRequiredService<RuleChangeProcessor>(), provider.GetRequiredKeyedService<RuleChangeProcessor>(key));
    }

    // Scenario: RPC-001/S-57 서비스 모드가 아닌 호스트와 등록 함수는 RPC 통로 객체를 만들지 않는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-57")]
    [InlineData(false)]
    public void BuildHost_StartPathNeverRegistersRpcChannelComponents(bool isService)
    {
        // Given
        _harness.IsService = isService;
        var environment = _harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        using var logger = new LoggerConfiguration().CreateLogger();
        // When
        using var host = new AgentHostFactory(environment, new HostStartSignal()).Build(loaded, logger);
        // Then
        Type[] rpcTypes = [typeof(RpcApplyTracker), typeof(RpcRuleApplier), typeof(RpcEventIntake), typeof(RpcEventProducer), typeof(RpcPipeServers), typeof(IRpcPipePort)];
        Assert.All(rpcTypes, type => Assert.Null(host.Services.GetService(type)));
        Assert.Null(host.Services.GetKeyedService<EventThrottle>(RpcChannelWiring.ServiceKey));
    }

    // Scenario: RPC-001/S-79 RPC 조립은 LDAP와 상태 있는 객체를 따로 쓰고 RPC 경로의 로그는 모두 같은 하나의 빈도 제한을 거친다
    [Fact]
    [Trait("Scenario", "RPC-001/S-79")]
    public void RegistrationFunction_RpcLogPaths_ShareOneRateLimitSoProbeAfterPathLogIsSuppressed()
    {
        // Given
        using var provider = WhenRpcChannelsAreRegistered(GivenLdapChannelsRegistered());
        var log = (ListAgentLog)provider.GetRequiredService<IAgentLog>();
        var gate = provider.GetRequiredService<RpcLogGate>();
        var badLine = "{\"x\":"u8.ToArray();
        // When: 경로 다섯 곳이 각자 종류의 로그를 한 번씩 남긴다
        var paths = new (RpcLogKind Kind, Action Trigger, Action<IAgentLog> Probe)[]
        {
            (RpcLogKind.UnreadableLine, () => provider.GetRequiredService<RpcEventLineReader>().TryRead(badLine, out _), l => l.Warning("probe")),
            (RpcLogKind.ForeignPid, () => provider.GetRequiredService<RpcEventIntake>().OpenConnection(1).Accept(RpcEvents.CallLine(processId: 2)), l => l.Warning("probe")),
            (RpcLogKind.HashCheck, () => provider.GetRequiredKeyedService<RulesetHashWatch>(RpcChannelWiring.ServiceKey).Check("aaaaaaaaaaaaaaaa"), l => l.Warning("probe")),
            (RpcLogKind.Applied, AppliedReport(provider), l => l.Information("probe")),
            (RpcLogKind.ConnectionPid, () => provider.GetRequiredService<RpcPipeServerOptions>().Log.Warning("connection"), l => l.Warning("probe")),
        };
        // Then: 같은 종류를 하나뿐인 빈도 제한으로 다시 남기면 억제된다
        foreach (var (kind, trigger, probe) in paths)
        {
            var before = log.All.Count;
            trigger();
            Assert.True(log.All.Count == before + 1, $"{kind} 경로가 로그를 한 줄 남기지 않았습니다");
            probe(gate.For(kind));
            Assert.True(log.All.Count == before + 1, $"{kind} 경로가 조립의 빈도 제한을 거치지 않습니다");
        }
    }

    // Scenario: RPC-001/S-79 RPC 조립은 LDAP와 상태 있는 객체를 따로 쓰고 RPC 경로의 로그는 모두 같은 하나의 빈도 제한을 거친다
    [Fact]
    [Trait("Scenario", "RPC-001/S-79")]
    public void RegistrationFunction_LdapLineReader_LogsEveryUnreadableLineWithoutRateLimit()
    {
        // Given
        using var provider = WhenRpcChannelsAreRegistered(GivenLdapChannelsRegistered());
        var log = (ListAgentLog)provider.GetRequiredService<IAgentLog>();
        var badLine = "{\"x\":"u8.ToArray();
        provider.GetRequiredService<RpcEventLineReader>().TryRead(badLine, out _);
        // When
        var ldap = provider.GetRequiredService<LdapEventLineReader>();
        ldap.TryRead(badLine, out _);
        ldap.TryRead(badLine, out _);
        // Then
        Assert.Equal(3, log.Warnings.Count);
    }

    private static Action AppliedReport(ServiceProvider provider) => () =>
    {
        var document = new RpcPublishedDocument(7, RpcGatedFlowHash, 2);
        var tracker = provider.GetRequiredService<RpcApplyTracker>();
        tracker.DocumentWritten(document);
        tracker.HandleReport(RpcEvents.Updated(new RpcProcess("lsass.exe", RpcEvents.DefaultProcessId), document));
    };

    private ServiceCollection GivenLdapChannelsRegistered()
    {
        var services = new ServiceCollection();
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        services.AddSingleton(_harness.CreateEnvironment());
        services.AddSingleton(AgentSettingsFactory.Create(new Dictionary<string, string?>(), context).Settings!);
        services.AddSingleton<IAgentLog>(new ListAgentLog());
        LdapChannelWiring.AddLdapChannels(services, new ScriptedRules(), new FakeEventTransport());
        return services;
    }

    private static ServiceProvider WhenRpcChannelsAreRegistered(ServiceCollection services)
    {
        RpcChannelWiring.AddRpcChannels(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
