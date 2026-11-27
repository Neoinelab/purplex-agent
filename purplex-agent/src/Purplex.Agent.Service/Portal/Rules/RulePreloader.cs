using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>
/// 서비스를 시작할 때 LDAP·RPC 규칙을 포털에서 동시에 미리 받는다(PORTAL-002 BR-35~BR-45). 한쪽의 실패나 지연이 다른 쪽을 막지 않는다.
/// 보호가 꺼졌거나 시작 때 이미 시작하지 못하는 종류(안전 잠금 거절)는 받지 않는다(BR-36).
/// 받기가 모두 끝나면 돌아온다. 적용은 기다리지 않는다. 시작 때 한 번만 하고 다시 연결할 때는 하지 않는다(BR-43).
/// </summary>
public sealed class RulePreloader
{
    private readonly RulePreloadFetch _fetch;
    private readonly RulePreloadApply _apply;
    private readonly RuleTurns _turns;

    public RulePreloader(RulePreloadFetch fetch, RulePreloadApply apply, RuleTurns turns)
    {
        _fetch = fetch;
        _apply = apply;
        _turns = turns;
    }

    /// <summary>서비스가 멈추면 취소 예외가 난다.</summary>
    public Task RunAsync(CancellationToken stop) =>
        Task.WhenAll(OneAsync(RuleDeployKind.Ldap, stop), OneAsync(RuleDeployKind.Rpc, stop));

    private async Task OneAsync(RuleDeployKind kind, CancellationToken stop)
    {
        var turn = _turns.For(kind);
        if (!turn.Enabled || turn.Failure == RuleStartFailure.NotSystem)
        {
            _fetch.Skipped(kind);
            return;
        }

        var loaded = await _fetch.FetchAsync(kind, stop).ConfigureAwait(false);
        if (loaded is not null)
        {
            _ = _apply.ApplyAsync(loaded, stop);
        }
    }
}
