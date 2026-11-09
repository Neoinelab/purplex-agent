using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Startup;

/// <summary>
/// LSASS에 DLL이 이미 있을 때의 경로(BR-49, BR-52). 주입하지 않고 파이프 연결만 30초 기다린다.
/// 시간이 지나도 상태를 fail로 두지 않는다. 파이프 서버가 계속 기다리고 DLL은 공유 메모리의 규칙으로 보호하기 때문이다.
/// </summary>
public sealed class ReconnectPath
{
    private readonly CrashMarkerKeeper _marker;
    private readonly ProtectionWaiter _waiter;
    private readonly PathServices _services;

    public ReconnectPath(CrashMarkerKeeper marker, ProtectionWaiter waiter, PathServices services)
    {
        _marker = marker;
        _waiter = waiter;
        _services = services;
    }

    /// <summary>30초 안에 연결되면 true. 시간이 지나도 예외 없이 false로 끝난다.</summary>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 이전 시작이 남긴 주입 사유는 DLL이 살아 있다는 사실로 풀린다(BR-55).
        _services.Reasons.Clear(StatusReasonSlot.Injection);
        _marker.BeginReconnect();
        var connected = await _waiter.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
        if (connected)
        {
            _services.Log.Information("LDAP DLL이 다시 연결되었습니다");
        }
        else if (!cancellationToken.IsCancellationRequested)
        {
            _services.Log.Warning("LDAP DLL이 30초 안에 다시 연결되지 않았습니다. 배경에서 계속 기다립니다");
        }

        return connected;
    }
}
