using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Collector;
using Purplex.Agent.Service.Health;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.LogCleanup;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Portal;
using Serilog;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>일반 호스트를 조립한다. 설정과 로거가 정해진 뒤에만 만들 수 있어 실행 시점에 부른다.</summary>
public sealed class AgentHostFactory
{
    internal const string WindowsServiceName = "PurplexAgent";

    private readonly ExecutionEnvironment _environment;
    private readonly HostStartSignal _signal;
    private readonly Action<IServiceCollection>? _overrides;

    /// <param name="overrides">모든 등록이 끝난 뒤 불러 뒤의 등록이 이기게 한다. 시험이 운영 체제 경계를 바꿔 끼울 때 쓴다.</param>
    public AgentHostFactory(ExecutionEnvironment environment, HostStartSignal signal, Action<IServiceCollection>? overrides = null)
    {
        _environment = environment;
        _signal = signal;
        _overrides = overrides;
    }

    public IHost Build(LoadedSettings loaded, Serilog.ILogger log) => Build(loaded, log, null);

    /// <param name="levelControl">실행 중 로그 수준을 바꾸는 입구(포털 log_level_change). 없으면 값만 든 대역을 쓴다.</param>
    public IHost Build(LoadedSettings loaded, Serilog.ILogger log, ILogLevelControl? levelControl)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            ContentRootPath = _environment.ApplicationDirectory,
        });

        // 수명 등록은 AddWindowsService보다 먼저여야 서비스로 뜰 때 SCM 수명이 이긴다.
        builder.Services.AddSingleton<IHostLifetime, QuietHostLifetime>();
        builder.Services.AddWindowsService(options => options.ServiceName = WindowsServiceName);
        // AddSerilog가 ILoggerFactory를 대체하므로 앞서 붙은 기본 공급자(EventLog 등)는 쓰이지 않는다. 호스트 오류는 에이전트 로그 파일로 간다.
        builder.Services.AddSerilog(log, dispose: false);
        builder.Services.AddSingleton(log);
        builder.Services.AddSingleton(loaded);
        builder.Services.AddSingleton(_signal);
        if (levelControl is not null)
        {
            builder.Services.AddSingleton(levelControl);
        }

        builder.Services.AddSingleton<AgentStartLog>();
        var serviceMode = AddServiceModeParts(builder.Services, loaded, log);
        if (_environment.IsService)
        {
            PortalWiring.AddPortal(builder.Services, loaded, _environment);
        }

        if (serviceMode)
        {
            // 가장 먼저 등록해 가장 늦게 멈춘다. 멈추는 동안 남는 경고도 Windows 이벤트 로그에 복사한다(PIPE-001 BR-61).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<WindowsEventLogLifetime>());
            // 바로 다음에 등록해 다른 멈춤 단계가 모두 끝난 뒤에 상태 파일에 off를 쓴다(HEALTH-001 BR-31).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<HealthShutdownRecord>());
            // 아래 보호 경로보다 먼저 등록했으므로 보호 경로가 모두 멈춘 뒤, off 쓰기 앞에 판정 작업이 멈춘다. 보호 경로의 멈춤 순서와 시간을 건드리지 않으려는 것이다(HEALTH-001 BR-31, BR-50).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<HealthLifetime>());
            // 호스트는 등록의 반대 순서로 멈춘다. 먼저 등록해 보호 경로가 먼저 멈추고 내장 필터는 남은 종료 시간만 기다리게 한다(RPC-005 BR-33).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<PlatformFilterService>());
            // 보호 경로보다 먼저 등록해 consumer가 멈춘 뒤에 메모리 큐를 WAL로 옮기고 스트림을 닫는다(COLL-001 BR-78, PIPE-001 BR-44).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<CollectorTransportLifetime>());
        }

        if (_environment.IsService)
        {
            // 지난 제거가 남긴 표시 파일은 멈춤 단계가 읽기 전에 시작 때 지운다(INS-003 BR-9).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<LeftoverMarkerStart>());
            // 토큰은 보호 시작 경로를 띄우기 전에 읽는다(PORTAL-001 BR-62).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<PortalHandlerStart>());
            builder.Services.AddHostedService(provider => provider.GetRequiredService<PortalPreparation>());
        }

        builder.Services.AddHostedService<AgentLifecycleService>();
        if (_environment.IsService)
        {
            // 나중에 등록해 보호 경로보다 먼저 멈춘다(PORTAL-001 BR-55).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<PortalConnectionService>());
        }

        if (serviceMode)
        {
            // 가장 나중에 등록해 가장 먼저 멈춘다. 정리 회차가 멈춤을 지연시키지 않게 하려는 것이다(LOG-001 BR-32).
            builder.Services.AddHostedService(provider => provider.GetRequiredService<LogCleanupWork>());
        }

        _overrides?.Invoke(builder.Services);
        return builder.Build();
    }

    /// <summary>
    /// 두 안전 잠금을 한 번씩 판단해, 허락한 보호의 통로만 조립한다(LDAP-002 BR-71, RPC-004 BR-8). 서비스 모드가 아니면 등록 함수를 부르지 않는다.
    /// 거절 로그는 LDAP 잠금 것을 먼저 남긴다.
    /// </summary>
    private bool AddServiceModeParts(IServiceCollection services, LoadedSettings loaded, Serilog.ILogger log)
    {
        var settings = loaded.Settings!;
        var inputs = new StartInputs(_environment.IsService, settings.ProtectionMode, _environment.AccountName);
        var ldap = new StartGate().Decide(inputs);
        var rpc = new RpcStartGate().Decide(inputs);
        ReportRefusals(services, [(ldap, StatusReasonSlot.Injection), (rpc, StatusReasonSlot.RpcRulesNotApplied)], log);
        NoteLsassSkipped(services, ldap);
        if (!ldap.ShouldStart && !rpc.ShouldStart)
        {
            return false;
        }

        services.AddSingleton(_environment);
        services.AddSingleton(settings);
        EventOutputWiring.AddAgentLog(services, log);
        services.AddSingleton<ShutdownWarnings>();
        SharedChannelWiring.AddSharedChannels(services);
        CollectorWiring.AddTransport(services);
        if (ldap.ShouldStart)
        {
            LdapChannelWiring.AddLdapOnlyChannels(services);
            EventOutputWiring.AddDirectoryEnrichment(services);
            WindowsProtectionWiring.AddAdapters(services);
        }

        if (rpc.ShouldStart)
        {
            RpcChannelWiring.AddRpcChannels(services);
            RpcProtectionWiring.AddRpcProtection(services);
        }

        // 내장 필터 서비스는 두 잠금 중 하나라도 허락하면 등록한다. 무엇을 할지는 같은 두 판정으로 서비스가 정한다(RPC-005 BR-29·30).
        PlatformFilterWiring.AddPlatformFilters(services);
        HealthWiring.AddHealth(services);
        LogCleanupWiring.AddLogCleanup(services);
        return true;
    }

    // 보호 부품이 없는 호스트에서도 조회가 이유를 답하게 안전 잠금 거절을 LSASS 주입 상황에 적는다(PORTAL-004 BR-27의 1줄).
    private static void NoteLsassSkipped(IServiceCollection services, StartDecision ldap)
    {
        if (ldap.StatusReason is not { } reason)
        {
            return;
        }

        services.AddSingleton(provider =>
        {
            var journal = new LsassInjectionJournal(provider.GetRequiredService<TimeProvider>());
            journal.Skip(reason[InjectionReasons.Prefix.Length..]);
            return journal;
        });
    }

    /// <summary>
    /// 거절 이유를 표의 글자 그대로 로그(INF)에 남기고, 사유가 있는 거절(SYSTEM이 아닌 계정)만 상태 사유를 켠다. 통로 객체는 만들지 않는다.
    /// 두 보호의 사유가 한 모음에 담기도록 모음은 하나만 만든다.
    /// </summary>
    private static void ReportRefusals(IServiceCollection services, (StartDecision Decision, StatusReasonSlot Slot)[] gates, Serilog.ILogger log)
    {
        StatusReasons? reasons = null;
        foreach (var (decision, slot) in gates)
        {
            if (decision.InfoLog is not null)
            {
                log.Information("{Message:l}", decision.InfoLog);
            }

            if (decision.StatusReason is not null)
            {
                reasons ??= new StatusReasons(new SerilogAgentLog(log));
                reasons.Set(slot, decision.StatusReason);
            }
        }

        if (reasons is not null)
        {
            services.AddSingleton(reasons);
        }
    }
}
