namespace Purplex.Agent.Core.Startup;

/// <summary>주입 한 구간의 완료 여부를 기록하고 공용 잠금을 놓는다.</summary>
public sealed class LsassInjectionLease : IDisposable
{
    private LsassInjectionCoordinator? _owner;
    private readonly string _participant;
    private bool _completed;

    internal LsassInjectionLease(LsassInjectionCoordinator owner, string participant, string? blockedReason)
    {
        _owner = owner;
        _participant = participant;
        BlockedReason = blockedReason;
    }

    public string? BlockedReason { get; }

    public void Complete(bool certainFailure)
    {
        if (!_completed)
        {
            _owner?.Complete(_participant, certainFailure);
            _completed = true;
        }
    }

    public void Dispose()
    {
        var owner = Interlocked.Exchange(ref _owner, null);
        if (owner is not null)
        {
            if (!_completed && BlockedReason is null)
            {
                owner.Complete(_participant, certainFailure: false);
            }

            owner.Release();
        }
    }
}
