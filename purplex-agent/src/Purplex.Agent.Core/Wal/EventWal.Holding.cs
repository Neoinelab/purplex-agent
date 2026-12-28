namespace Purplex.Agent.Core.Wal;

/// <summary>디스크 사용률 상한에서 쓰지 못한 묶음을 붙잡아 두는 일(PIPE-001 BR-42).</summary>
public sealed partial class EventWal
{
    private static readonly TimeSpan DiskRecheck = TimeSpan.FromSeconds(1);

    // 여기서 묶음을 버리면 먼저 받은 이벤트부터 잃는다. 대기열 앞에 되돌려 두면 대기열이 찬 뒤 새 이벤트가 버려진다.
    private void HoldBatch(List<WalQueued> batch, long generation, WalBatchResult result)
    {
        lock (_gate)
        {
            if (generation == _generation)
            {
                _writeErrors += result.Errors;
                NoteFailedBatchLocked(result);
            }
        }

        ReturnBatch(batch, generation);
    }
}
