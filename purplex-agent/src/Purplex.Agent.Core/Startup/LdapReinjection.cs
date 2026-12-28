using System.Collections.Immutable;
using System.Threading.Channels;

namespace Purplex.Agent.Core.Startup;

/// <summary>다시 주입할 때 쓰는 협력자 셋. 대상 확인, 새 주입 경로, 제거 신호.</summary>
public sealed record ReinjectionPorts(InjectionRoutes Routes, NewInjectionPath NewPath, IUnloadSignal Unload);

/// <summary>
/// LDAP DLL이 스스로 빠지면 1분, 5분, 15분 뒤에 다시 주입한다(D-32). 주입하지 못한 것도 한 번으로 세고, 세 번을 넘기면 멈추고 상태 사유를 남겨 둔다.
/// 크래시 방지 표시, 보호 프로세스 확인, ntdsai 빌드 확인은 처음 주입과 같은 경로가 그대로 한다.
/// </summary>
public sealed class LdapReinjection
{
    private static readonly ImmutableArray<TimeSpan> Delays = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];
    private static readonly TimeSpan LongProtection = TimeSpan.FromHours(24);

    // 풀기에 실패하면 DLL이 사유를 두 번 보낸다. 마지막 사유가 DLL의 최종 상태이므로 하나만 남긴다.
    private readonly Channel<Release> _releases = Channel.CreateBounded<Release>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

    private readonly object _gate = new();
    private readonly ReinjectionPorts _ports;
    private readonly PathServices _services;
    private DateTimeOffset? _protectedSince;
    private int _used;

    public LdapReinjection(ReinjectionPorts ports, ProtectionWaiter waiter, PathServices services)
    {
        ArgumentNullException.ThrowIfNull(waiter);
        _ports = ports;
        _services = services;
        waiter.ProtectionAdded += (_, _) => NoteAdded();
        waiter.ProtectionRemoved += (_, reason) => NoteRemoved(reason);
    }

    /// <summary>시작 경로가 끝난 뒤부터 서비스가 멈출 때까지 해제 보고를 기다린다. 취소되면 예외 없이 끝난다.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                var release = await _releases.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                await RecoverAsync(release, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 서비스가 멈추는 중이다. 다시 주입하지 않는다(BR-59).
        }
    }

    private async Task RecoverAsync(Release release, CancellationToken cancellationToken)
    {
        if (release.AfterLongProtection)
        {
            _used = 0;
        }

        if (!Allows(release))
        {
            return;
        }

        if (_used == Delays.Length)
        {
            _services.Log.Error($"LDAP DLL 다시 주입을 {Delays.Length}번 시도했지만 보호가 돌아오지 않아 멈춥니다. 원인을 해결하고 서비스를 다시 시작하세요");
            return;
        }

        var delay = Delays[_used++];
        _services.Log.Warning($"LDAP 보호가 풀려 {delay.TotalMinutes:0}분 뒤에 다시 주입합니다 ({_used}/{Delays.Length}, 사유 {release.Reason})");
        await Task.Delay(delay, _services.Clock, cancellationToken).ConfigureAwait(false);
        if (_releases.Reader.TryRead(out var later) && !Allows(later))
        {
            return;
        }

        if (_ports.Unload.IsSignaled())
        {
            _services.Log.Warning("DLL 제거 신호가 켜져 있어 LDAP DLL을 다시 주입하지 않습니다");
            return;
        }

        await InjectGuardedAsync(release, cancellationToken).ConfigureAwait(false);
    }

    private bool Allows(Release release)
    {
        if (LdapReleaseReasons.AllowsReinjection(release.Reason))
        {
            return true;
        }

        _services.Log.Warning($"다시 주입해도 되는 해제 사유가 아니어서 LDAP DLL을 다시 주입하지 않습니다 (사유 {release.Reason})");
        return false;
    }

    /// <summary>배경 작업의 바깥 경계다. 예외가 나도 다음 차례로 넘어간다.</summary>
    private async Task InjectGuardedAsync(Release release, CancellationToken cancellationToken)
    {
        try
        {
            await InjectAsync(release, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
        {
            _services.Log.Error($"LDAP DLL을 다시 주입하는 중 오류가 났습니다: {exception.GetType().Name}");
            TryNextTurn(release);
        }
    }

    private async Task InjectAsync(Release release, CancellationToken cancellationToken)
    {
        var route = _ports.Routes.Choose();
        switch (route.Kind)
        {
            case RouteKind.Reconnect:
                // 오래 걸리는 요청이 DLL 안에 남아 아직 내리지 못했다. 다음 차례에 다시 본다.
                _services.Log.Warning("LDAP DLL이 아직 LSASS에 남아 있어 이번에는 다시 주입하지 않습니다");
                TryNextTurn(release);
                return;
            case RouteKind.Blocked:
                _services.SetInjectionReason(route.Cause!);
                _services.Journal?.Skip(route.Cause!);
                TryNextTurn(release);
                return;
            default:
                if (!await _ports.NewPath.RunAsync(route.Request!, cancellationToken).ConfigureAwait(false))
                {
                    TryNextTurn(release);
                }

                return;
        }
    }

    // LSASS에 DLL이 없으면 해제 보고가 다시 오지 않으므로 직접 다음 차례를 만든다. 그사이 새 보고가 왔으면 그것이 최종 상태다.
    private void TryNextTurn(Release release)
    {
        lock (_gate)
        {
            if (!_releases.Reader.TryPeek(out _))
            {
                _releases.Writer.TryWrite(release with { AfterLongProtection = false });
            }
        }
    }

    private void NoteAdded()
    {
        lock (_gate)
        {
            _protectedSince = _services.Clock.GetUtcNow();
        }
    }

    private void NoteRemoved(string reason)
    {
        lock (_gate)
        {
            var lasted = _protectedSince is { } since && _services.Clock.GetUtcNow() - since >= LongProtection;
            _protectedSince = null;
            _releases.Writer.TryWrite(new Release(reason, lasted));
        }
    }

    private sealed record Release(string Reason, bool AfterLongProtection);
}
