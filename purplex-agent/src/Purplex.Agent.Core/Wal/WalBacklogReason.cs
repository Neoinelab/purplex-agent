using System.Globalization;
using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Wal;

/// <summary>상태 사유를 켜는 못 보낸 수 T와 숫자 갱신 간격을 재는 시계.</summary>
public sealed record WalBacklogSetup(int Threshold, TimeProvider Clock);

/// <summary>
/// 두 채널의 못 보낸 수 합 N이 T보다 크면 상태 사유를 켜고, T 이하면 바로 끈다(PIPE-001 BR-35~BR-38).
/// 켜진 동안 숫자는 60초에 한 번까지만 바꾼다. 사유 글자가 바뀔 때마다 경고 로그와 Windows 이벤트 로그가 생기기 때문이다.
/// </summary>
public sealed class WalBacklogReason
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(60);

    private readonly object _gate = new();
    private readonly WalBacklogSetup _setup;
    private readonly StatusReasons _reasons;
    private DateTimeOffset? _lastSet;

    public WalBacklogReason(WalBacklogSetup setup, StatusReasons reasons)
    {
        _setup = setup;
        _reasons = reasons;
    }

    public void Update(long ldapPending, long rpcPending)
    {
        var pending = ldapPending + rpcPending;
        lock (_gate)
        {
            if (pending <= _setup.Threshold)
            {
                _lastSet = null;
                _reasons.Clear(StatusReasonSlot.WalBacklog);
                return;
            }

            var now = _setup.Clock.GetUtcNow();
            if (_lastSet is { } last && now - last < RefreshInterval)
            {
                return;
            }

            _lastSet = now;
            _reasons.Set(StatusReasonSlot.WalBacklog, string.Format(
                CultureInfo.InvariantCulture, "agent-fail: unconsumed WAL records {0} exceed {1}", pending, _setup.Threshold));
        }
    }
}
