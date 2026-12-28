using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Core.Wal;

public sealed partial class EventWal
{
    private long _failedBatches;
    private string _lastFailureKind = string.Empty;

    /// <summary>
    /// 묶음 쓰기가 3번 모두 실패한 횟수와 마지막 원인(HEALTH-001 BR-13). 이벤트는 잃지 않고 붙잡아 두지만 다시 쓰다 실패할 때마다 센다. 쓰기 대기열 가득 참, 너무 큰 문서, 읽을 수 없음,
    /// 멈출 때 못 옮김은 쓰기가 실패한 것이 아니므로 세지 않는다. 판정이 지난 값과 견주어 새 실패를 알아낸다.
    /// </summary>
    public QueueFailureMark ReadQueueFailures()
    {
        lock (_gate)
        {
            return new QueueFailureMark(_failedBatches, _lastFailureKind);
        }
    }

    private void NoteFailedBatchLocked(WalBatchResult result)
    {
        if (result.FailureKind is { } kind)
        {
            _failedBatches++;
            _lastFailureKind = kind;
        }
    }
}
