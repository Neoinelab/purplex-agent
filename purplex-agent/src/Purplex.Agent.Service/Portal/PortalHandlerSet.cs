using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>포털 메시지 종류마다 붙일 처리(PORTAL-001 BR-35의 자리). 규칙 배포·조회 네 개와 로그 다섯 개이다.</summary>
public sealed class PortalHandlerSet
{
    public PortalHandlerSet(IReadOnlyDictionary<string, IPortalHandler> handlers)
    {
        Handlers = handlers;
    }

    public IReadOnlyDictionary<string, IPortalHandler> Handlers { get; }
}

/// <summary>
/// 서비스를 시작할 때 처리를 나누기 표에 붙인다. 이미 다른 처리가 붙은 자리는 그대로 둔다(자리마다 처리는 하나뿐이다, PORTAL-001 BR-35).
/// 연결보다 먼저 붙어야 처음 받는 메시지부터 처리된다.
/// </summary>
public sealed class PortalHandlerStart : IHostedService
{
    private readonly PortalDispatchTable _table;
    private readonly PortalHandlerSet _set;

    public PortalHandlerStart(PortalDispatchTable table, PortalHandlerSet set)
    {
        _table = table;
        _set = set;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var (messageType, handler) in _set.Handlers)
        {
            try
            {
                _table.Attach(messageType, handler);
            }
            catch (InvalidOperationException)
            {
                // 그 자리에는 이미 처리가 붙어 있다. 먼저 붙은 처리를 그대로 쓴다.
            }
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
