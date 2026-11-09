namespace Purplex.Agent.Core.Events;

/// <summary>
/// 처리 수와 차단 수(BR-63). 초당 처리량 제한을 통과한 일반 이벤트만 센다. 관리 이벤트는 세지 않고, 서비스가 시작되면 0이다.
/// 처리 스레드가 쓰고 상태 읽기가 다른 스레드에서 읽으므로 원자적으로 올린다.
/// </summary>
public sealed class RuntimeCounters
{
    private long _processed;
    private long _blocked;

    public long Processed => Interlocked.Read(ref _processed);

    public long Blocked => Interlocked.Read(ref _blocked);

    public void RecordGeneral(bool blocked)
    {
        Interlocked.Increment(ref _processed);
        if (blocked)
        {
            Interlocked.Increment(ref _blocked);
        }
    }
}
