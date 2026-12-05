using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Fakes.Portal;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 포털 연결의 OS·네트워크 경계를 대신하는 Fake 묶음(PORTAL-001 BR-64). 시험 도구가 컨테이너 등록 위에 얹는다.
/// PORTAL-002·003 시험도 같은 묶음을 쓴다. 이 묶음이 등록하는 포트: IPortalConnector, IPortalTokenFile, IPortalRandom, IAgentIpSource,
/// IUninstallState, IResourceMeter, IAgentLog, ICollectorListClient(PORTAL-003), IRuleExportSource.
/// </summary>
public sealed class PortalFakeSet
{
    public PortalFakeSet(TimeProvider clock, CallOrder order, PortalTokenFileRead tokenFile)
    {
        Portal = new MemoryPortal(clock, order);
        Token = new FakePortalTokenFile(tokenFile, order);
        Collectors = new MemoryCollectorPortal(clock);
        RuleExport = new MemoryRuleExport(clock, order);
    }

    /// <summary>값이 있으면 이벤트 전송 창구를 이것으로 바꾼다.</summary>
    public IEventTransport? Transport { get; set; }

    public MemoryPortal Portal { get; }

    public FakePortalTokenFile Token { get; }

    /// <summary>Collector 목록 REST 모의 포털(PORTAL-003). 정하지 않으면 실행 중인 노드 하나를 곧바로 돌려줘서 다른 시험에 경고를 남기지 않는다.</summary>
    public MemoryCollectorPortal Collectors { get; }

    /// <summary>선적재(WebSocket 연결 앞)가 쓰는 규칙 내려받기 모의. 기본 응답은 204(규칙 없음). PORTAL-002 도구는 자기 것을 뒤에 등록해 덮어쓴다.</summary>
    public MemoryRuleExport RuleExport { get; }

    public PortalLog Log { get; } = new();

    public FixedPortalRandom Random { get; } = new();

    public FixedAgentIp Ip { get; } = new();

    public FixedUninstallState Uninstall { get; } = new();

    /// <summary>참이면 "제거 중" 입력을 가짜로 바꾸지 않고 실제 조립의 것을 쓴다(INS-003 제거 표시 파일 시험).</summary>
    public bool KeepRealUninstallState { get; set; }

    public FakeResourceMeter Meter { get; } = new();

    public void Register(IServiceCollection services)
    {
        services.AddSingleton<IPortalConnector>(Portal);
        services.AddSingleton<ICollectorListClient>(Collectors);
        services.AddSingleton<IRuleExportSource>(RuleExport);
        services.AddSingleton<IPortalTokenFile>(Token);
        services.AddSingleton<IPortalRandom>(Random);
        services.AddSingleton<IAgentIpSource>(Ip);
        if (!KeepRealUninstallState)
        {
            services.AddSingleton<IUninstallState>(Uninstall);
        }

        services.AddSingleton<IResourceMeter>(Meter);
        services.AddSingleton<IAgentLog>(Log);
        if (Transport is not null)
        {
            services.AddSingleton(Transport);
        }
    }
}
