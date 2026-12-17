using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Infrastructure.Accounts;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Portal;
using Purplex.Agent.Service.Portal.Rules;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 포털 규칙 배포·조회·선적재(PORTAL-002)의 부품을 등록한다. 안전 잠금이 모두 거절한 호스트에서도 조회는 파일을 읽어 답해야 하므로(BR-20),
/// 보호 부품이 등록하지 않은 규칙 파일·정규화 부품은 여기서 채운다. 보호 부품이 있으면 그것을 쓴다.
/// </summary>
internal static class PortalRuleWiring
{
    private const string RpcKey = RpcChannelWiring.ServiceKey;

    public static void AddRules(IServiceCollection services)
    {
        AddFileParts(services);
        AddTurns(services);
        services.AddSingleton<IUserSidRetryPublisher>(provider => new UserSidRetryPublisher(
            new RuleDocumentSaver(provider.GetRequiredService<RuleFileStore>(), provider.GetRequiredService<RuleFileBaseline>()),
            provider.GetRequiredService<IHookDocumentSink>(), provider.GetRequiredService<RuleFileBaseline>()));
        services.AddSingleton(provider => CreateDeployers(provider));
        services.AddSingleton<IRuleExportSource, HttpRuleExportSource>();
        services.AddSingleton<RuleDeployWaiting>();
        services.AddSingleton<RuleDeployService>();
        services.AddSingleton<RuleExportAttemptor>();
        services.AddSingleton<RulePreloadFetch>();
        services.AddSingleton<RulePreloadApply>();
        services.AddSingleton<RulePreloader>();
        services.AddSingleton<PortalStartSequence>();
    }

    /// <summary>두 종류의 차례. 보호 시작 경로도 같은 객체에 시작 상태를 알리므로 시작 경로 등록과 포털 등록 어느 쪽에서든 한 번만 등록한다.</summary>
    internal static void AddTurns(IServiceCollection services) =>
        services.TryAddSingleton(provider => CreateTurns(provider.GetRequiredService<AgentSettings>(), provider.GetRequiredService<ExecutionEnvironment>()));

    /// <summary>종류마다 배포·조회 처리를 만든다. 키는 메시지 종류이다.</summary>
    public static IEnumerable<KeyValuePair<string, Purplex.Agent.Core.Portal.IPortalHandler>> Handlers(IServiceProvider provider)
    {
        var service = provider.GetRequiredService<RuleDeployService>();
        var replies = provider.GetRequiredService<Purplex.Agent.Service.Portal.PortalReplies>();
        var turns = provider.GetRequiredService<RuleTurns>();
        var rpcTurn = turns.Rpc;
        var pipeline = provider.GetRequiredService<RuleNormalizationPipeline>();
        // 조회 응답은 기억한 SID를 쓰되 실패 횟수와 경고를 바꾸지 않는다(AGT-002 BR-21).
        var ldapPipeline = provider.GetService<GroupSidMemory>() is { } memory ? pipeline.Using(memory.Peek) : pipeline;
        var settings = provider.GetRequiredService<AgentSettings>();
        var ldapPull = LdapPull(provider, settings);
        var rpcPull = RpcPull(provider, settings, Assembled(rpcTurn));
        return
        [
            new("ldap_config_push", new RuleDeployMessageHandler(RuleDeployKind.Ldap, service, replies)),
            new("rpc_config_push", new RuleDeployMessageHandler(RuleDeployKind.Rpc, service, replies)),
            new("ldap_config_pull", new RulePullMessageHandler(new RulePullReader(ldapPipeline, ldapPull, turns.Ldap), replies)),
            new("rpc_config_pull", new RulePullMessageHandler(new RulePullReader(pipeline, rpcPull, turns.Rpc), replies)),
        ];
    }

    private static RulePullSource LdapPull(IServiceProvider provider, AgentSettings settings)
    {
        var state = new LdapPullState(
            provider.GetRequiredService<RuleApplyHistoryStore>(),
            provider.GetRequiredService<LsassInjectionJournal>(),
            new LdapApplyView(provider.GetService<ApplyTracker>(), provider.GetRequiredService<StatusReasons>()));
        var updates = provider.GetService<UserSidUpdates>();
        var tracker = provider.GetService<ApplyTracker>();
        return RulePullSource.ForLdap(provider.GetRequiredService<RuleFileStore>(), state, settings) with
        {
            UserSidFailure = () => updates?.FailureFor(tracker?.LastApplied),
            RejectedUserSidFile = () => updates?.RejectedFile,
        };
    }

    private static RulePullSource RpcPull(IServiceProvider provider, AgentSettings settings, bool assembled)
    {
        var tracker = assembled ? provider.GetRequiredService<RpcApplyTracker>() : null;
        var source = RulePullSource.ForRpc(provider.GetRequiredKeyedService<RuleFileStore>(RpcKey), new RpcPullState(tracker, provider.GetRequiredService<StatusReasons>()), settings);
        return assembled && provider.GetService<RpcNotInjectedReader>() is { } items ? source with { NotInjected = items.Read } : source;
    }

    private static void AddFileParts(IServiceCollection services)
    {
        services.TryAddSingleton<IRuleFileSystem, PhysicalRuleFileSystem>();
        services.TryAddSingleton(provider => new NativeRuleDocumentValidator(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory));
        services.TryAddSingleton<IRuleDocumentValidator>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
        services.TryAddSingleton<IRuleNormalizer>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
        services.TryAddSingleton<ISidResolver, WindowsSidResolver>();
        services.TryAddSingleton<RuleNormalizationPipeline>();
        services.TryAddSingleton(provider => new RuleFileStore(provider.GetRequiredService<AgentSettings>().LdapRulesPath, provider.GetRequiredService<IRuleFileSystem>()));
        services.TryAddKeyedSingleton(RpcKey, (provider, _) => new RuleFileStore(provider.GetRequiredService<AgentSettings>().RpcRulesPath, provider.GetRequiredService<IRuleFileSystem>()));
        services.TryAddSingleton(provider => new RuleApplyHistoryStore(
            Path.Combine(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory, LdapChannelWiring.HistoryFileName),
            provider.GetRequiredService<Purplex.Agent.Core.Logging.IAgentLog>()));
        // 안전 잠금이 모두 거절한 호스트에도 조회가 읽을 주입 상황은 있어야 한다.
        services.TryAddSingleton<LsassInjectionJournal>();
    }

    // 모드가 켠 종류에서 안전 잠금이 거절했으면 시작하지 못한 것으로 정해 둔다. 기다리던 배포가 바로 M6으로 답한다(BR-20).
    private static RuleTurns CreateTurns(AgentSettings settings, ExecutionEnvironment environment)
    {
        var inputs = new StartInputs(environment.IsService, settings.ProtectionMode, environment.AccountName);
        var ldap = new RuleTurn(RuleDeployKind.Ldap, settings.ProtectionMode);
        var rpc = new RuleTurn(RuleDeployKind.Rpc, settings.ProtectionMode);
        if (ldap.Enabled && !new StartGate().Decide(inputs).ShouldStart)
        {
            ldap.StartupFailed(RuleStartFailure.NotSystem);
        }

        if (rpc.Enabled && !new RpcStartGate().Decide(inputs).ShouldStart)
        {
            rpc.StartupFailed(RuleStartFailure.NotSystem);
        }

        return new RuleTurns(ldap, rpc);
    }

    // LDAP-009: 한 번 조회해 만든 문서를 저장과 전달까지 함께 쓴다.
    private static RuleCheckResult LdapCheck(HookDocumentFactory factory, RuleFileContent file)
    {
        var outcome = factory.Create(file);
        return new RuleCheckResult(outcome.Document is null ? outcome.Errors : [], outcome.OffsetsUnavailable)
        {
            UpdatedAt = outcome.Document?.UpdatedAt,
            PreparedLdap = outcome.Document,
        };
    }

    private static RuleCheckResult RpcCheck(RpcDocumentFactory factory, RuleFileContent file)
    {
        var outcome = factory.Create(file);
        return new RuleCheckResult(outcome.Document is null ? outcome.Errors : [], false) { UpdatedAt = outcome.Document?.UpdatedAt };
    }

    // 보호 부품은 모드가 켜고 안전 잠금이 허락한 종류에만 조립된다. 그 밖의 종류는 배포 부품이 없고 M5·M6으로 거절된다.
    private static RuleDeployers CreateDeployers(IServiceProvider provider)
    {
        var turns = provider.GetRequiredService<RuleTurns>();
        return new RuleDeployers(
            Assembled(turns.Ldap) ? CreateLdap(provider) : null,
            Assembled(turns.Rpc) ? CreateRpc(provider) : null);
    }

    private static bool Assembled(RuleTurn turn) => turn.Enabled && turn.Failure != RuleStartFailure.NotSystem;

    private static RuleKindDeploy CreateLdap(IServiceProvider provider)
    {
        var factory = provider.GetRequiredService<HookDocumentFactory>();

        var saver = new RuleDocumentSaver(provider.GetRequiredService<RuleFileStore>(), provider.GetRequiredService<RuleFileBaseline>());
        var sink = provider.GetRequiredService<IHookDocumentSink>();
        var pipeline = new RuleDeployPipeline(new RuleDocumentCheck(file => LdapCheck(factory, file)), saver,
            new LdapRuleDelivery(sink));
        return new RuleKindDeploy(pipeline, saver);
    }

    private static RuleKindDeploy CreateRpc(IServiceProvider provider)
    {
        var factory = provider.GetRequiredService<RpcDocumentFactory>();
        var applier = provider.GetRequiredService<RpcRuleApplier>();
        var filters = provider.GetRequiredService<IPlatformFilterReprocessor>();

        var saver = new RuleDocumentSaver(provider.GetRequiredKeyedService<RuleFileStore>(RpcKey), provider.GetRequiredKeyedService<RuleFileBaseline>(RpcKey));
        var pipeline = new RuleDeployPipeline(new RuleDocumentCheck(file => RpcCheck(factory, file)), saver, new RpcRuleDelivery(applier, filters));
        return new RuleKindDeploy(pipeline, saver);
    }
}
