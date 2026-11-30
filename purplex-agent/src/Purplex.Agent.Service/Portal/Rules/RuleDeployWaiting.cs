using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>차례를 기다린 결과. 차례를 얻었으면 Lease가 있고, 제한 시간이 지났으면 TimedOut이다.</summary>
public sealed record RuleQueueEntry(RuleTurnLease? Lease, bool TimedOut);

/// <summary>
/// 종류별 차례에 줄을 서고 제한 시간(60초)을 시계로 센다(PORTAL-002 BR-24). 제한은 메시지를 받은 때부터이고 차례를 얻은 뒤의 처리 시간은 넣지 않는다.
/// 줄은 이 함수를 부른 순서대로 선다. 서비스가 멈추면 취소 예외가 나고 줄에서 빠진다(BR-29).
/// </summary>
public sealed class RuleDeployWaiting
{
    private static readonly TimeSpan TurnLimit = TimeSpan.FromSeconds(60);

    private readonly RuleTurns _turns;
    private readonly TimeProvider _clock;

    public RuleDeployWaiting(RuleTurns turns, TimeProvider clock)
    {
        _turns = turns;
        _clock = clock;
    }

    public DateTimeOffset Now => _clock.GetUtcNow();

    public RuleTurn For(RuleDeployKind kind) => _turns.For(kind);

    /// <summary>포털 배포 차례. 60초 안에 얻지 못하면 TimedOut이다.</summary>
    public async Task<RuleQueueEntry> EnterWithLimitAsync(RuleDeployKind kind, CancellationToken stop)
    {
        using var limit = new CancellationTokenSource(TurnLimit, _clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, limit.Token);
        try
        {
            return new RuleQueueEntry(await _turns.For(kind).EnterAsync(linked.Token).ConfigureAwait(false), false);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested && limit.IsCancellationRequested)
        {
            return new RuleQueueEntry(null, true);
        }
    }

    /// <summary>선적재 적용 차례. 제한 없이 기다린다.</summary>
    public async Task<RuleTurnLease> EnterAsync(RuleDeployKind kind, CancellationToken stop) =>
        await _turns.For(kind).EnterAsync(stop).ConfigureAwait(false);
}
