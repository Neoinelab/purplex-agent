using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Purplex.Agent.Service.Hosting;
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
        builder.Services.AddHostedService<AgentLifecycleService>();
        return builder.Build();
    }
}
