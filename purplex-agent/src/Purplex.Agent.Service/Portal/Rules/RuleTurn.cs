using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>배포 차례 하나를 얻은 표시. 버리면 다음 차례가 시작한다.</summary>
public sealed class RuleTurnLease : IDisposable
{
    private readonly SemaphoreSlim _turn;
    private int _released;

    internal RuleTurnLease(SemaphoreSlim turn)
    {
        _turn = turn;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            _turn.Release();
        }
    }
}

/// <summary>
/// 한 종류(LDAP 또는 RPC)의 규칙 처리 차례와 시작 상태(PORTAL-002 BR-20·BR-23). 차례는 한 번에 하나이고 들어온 순서를 지킨다.
/// 시작 때 적용(첫 문서 쓰기)이 끝나야 배포가 차례를 얻고, 파일 감시의 처리는 차례가 비어 있을 때만 돈다.
/// </summary>
public sealed class RuleTurn : IDisposable
{
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly TaskCompletionSource _startup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _failure = -1;

    public RuleTurn(RuleDeployKind kind, ProtectionMode mode)
    {
        Kind = kind;
        Mode = mode;
        Enabled = mode == ProtectionMode.Both || (kind == RuleDeployKind.Ldap ? mode == ProtectionMode.Ldap : mode == ProtectionMode.Rpc);
    }

    public RuleDeployKind Kind { get; }

    public ProtectionMode Mode { get; }

    /// <summary><c>ProtectionMode</c>가 이 종류를 켰는지.</summary>
    public bool Enabled { get; }

    /// <summary>시작하지 못한 원인. 아직 알 수 없거나 문제가 없으면 null이다.</summary>
    public RuleStartFailure? Failure => Volatile.Read(ref _failure) is var value and >= 0 ? (RuleStartFailure)value : null;

    public void Dispose() => _turn.Dispose();

    public void StartupDone() => _startup.TrySetResult();

    /// <summary>시작하지 못했다. 기다리던 배포가 바로 거절되도록 시작 때 적용도 끝난 것으로 한다.</summary>
    public void StartupFailed(RuleStartFailure cause)
    {
        Volatile.Write(ref _failure, (int)cause);
        _startup.TrySetResult();
    }

    /// <summary>차례를 줄 세우고(호출한 순서대로) 시작 때 적용이 끝나기를 기다린다. 취소되면 줄에서 빠진다.</summary>
    public async Task<RuleTurnLease> EnterAsync(CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        var lease = new RuleTurnLease(_turn);
        try
        {
            await _startup.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    /// <summary>파일 감시의 처리를 차례가 비어 있을 때만 돌린다. 배포가 기다리거나 처리 중이면 건너뛰고 다음 주기에 다시 본다(BR-26).</summary>
    public void RunWhenFree(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (!_turn.Wait(0))
        {
            return;
        }

        try
        {
            work();
        }
        finally
        {
            _turn.Release();
        }
    }
}

/// <summary>두 종류의 차례. 컨테이너의 싱글톤이다.</summary>
public sealed class RuleTurns : IDisposable
{
    public RuleTurns(RuleTurn ldap, RuleTurn rpc)
    {
        Ldap = ldap;
        Rpc = rpc;
    }

    public RuleTurn Ldap { get; }

    public RuleTurn Rpc { get; }

    public RuleTurn For(RuleDeployKind kind) => kind == RuleDeployKind.Ldap ? Ldap : Rpc;

    public void Dispose()
    {
        Ldap.Dispose();
        Rpc.Dispose();
    }
}
