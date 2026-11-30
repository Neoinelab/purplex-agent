using Purplex.Agent.Service.Portal.Rules;

namespace Purplex.Agent.Service.Portal;

/// <summary>포털 쪽 시작 순서: 규칙을 REST로 미리 받은 뒤 WebSocket 연결을 시작한다(PORTAL-002 BR-35·BR-42). 적용은 기다리지 않는다.</summary>
public sealed class PortalStartSequence
{
    private readonly RulePreloader _preloader;
    private readonly PortalConnectionLoop _loop;

    public PortalStartSequence(RulePreloader preloader, PortalConnectionLoop loop)
    {
        _preloader = preloader;
        _loop = loop;
    }

    /// <summary>멈출 때 살아 있는 세션을 돌려준다(<see cref="PortalConnectionLoop.RunAsync"/>와 같다).</summary>
    public async Task<PortalSession?> RunAsync(CancellationToken stop)
    {
        try
        {
            await _preloader.RunAsync(stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return null;
        }

        return await _loop.RunAsync(stop).ConfigureAwait(false);
    }
}
