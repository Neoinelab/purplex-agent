using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Logging;
using Serilog;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>일반 호스트를 조립한다. 설정과 로거가 정해진 뒤에만 만들 수 있어 실행 시점에 부른다.</summary>
public sealed class AgentHostFactory
{
    private const string WindowsServiceName = "PurplexAgent";

    private readonly ExecutionEnvironment _environment;
    private readonly HostStartSignal _signal;

    public AgentHostFactory(ExecutionEnvironment environment, HostStartSignal signal)
    {
        _environment = environment;
        _signal = signal;
    }

    public IHost Build(LoadedSettings loaded, Serilog.ILogger log)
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
        builder.Services.AddSingleton<AgentStartLog>();
        var serviceMode = AddServiceModeParts(builder.Services, loaded, log);
        builder.Services.AddHostedService<AgentLifecycleService>();
        if (serviceMode)
        {
            builder.Services.AddHostedService(provider => provider.GetRequiredService<PlatformFilterService>());
        }

        return builder.Build();
    }

    /// <summary>
    /// 안전 잠금이 시작을 허락한 호스트에서만 LDAP 통로를 조립한다(LDAP-002 BR-71). 서비스 모드가 아니면 등록 함수를 부르지 않는다.
    /// </summary>
    private bool AddServiceModeParts(IServiceCollection services, LoadedSettings loaded, Serilog.ILogger log)
    {
        var settings = loaded.Settings!;
        var decision = new StartGate().Decide(new StartInputs(_environment.IsService, settings.ProtectionMode, _environment.AccountName));
        if (!decision.ShouldStart)
        {
            ReportRefusal(services, decision, log);
            return false;
        }

        services.AddSingleton(_environment);
        services.AddSingleton(settings);
        services.AddSingleton<IAgentLog>(new SerilogAgentLog(log));
        LdapChannelWiring.AddLdapChannels(services, new CountingEventTransport());
        WindowsProtectionWiring.AddAdapters(services);
        PlatformFilterWiring.AddPlatformFilters(services);
        return true;
    }

    /// <summary>거절 이유를 BR-1 표의 글자 그대로 로그(INF)에 남기고, 사유가 있는 거절(SYSTEM이 아닌 계정)만 상태 사유를 켠다. 통로 객체는 만들지 않는다.</summary>
    private static void ReportRefusal(IServiceCollection services, StartDecision decision, Serilog.ILogger log)
    {
        if (decision.InfoLog is not null)
        {
            log.Information("{Message:l}", decision.InfoLog);
        }

        if (decision.StatusReason is not null)
        {
            var reasons = new StatusReasons(new SerilogAgentLog(log));
            reasons.Set(StatusReasonSlot.Injection, decision.StatusReason);
            services.AddSingleton(reasons);
        }
    }
}
