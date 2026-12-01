using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// 못 보낸 WAL 이벤트 수로 상태 사유를 다시 판단한다(PIPE-001 BR-36). 주기 처리(100ms)가 부른다.
/// 수가 바뀌는 곳(묶음 쓰기, 진행 위치 옮기기, 시작 확인)이 여러 곳이라 짧은 주기로 읽는 쪽을 골랐다. 60초 제한은 Core가 한다.
/// </summary>
public sealed class WalBacklogCheck
{
    private readonly EventConsumerSources _sources;
    private readonly WalBacklogReason _reason;

    public WalBacklogCheck(EventConsumerSources sources, WalBacklogReason reason)
    {
        _sources = sources;
        _reason = reason;
    }

    public void Tick() => _reason.Update(_sources.Ldap.PendingCount, _sources.Rpc.PendingCount);
}
