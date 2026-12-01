namespace Purplex.Agent.Core.Health;

/// <summary>루프백 TCP 연결 확인(HEALTH-001 BR-9). 닿으면 true, 거부·시간 초과·소켓 오류는 false이고 그 밖의 예외는 그대로 던진다.</summary>
public interface ILoopbackPortProbe
{
    Task<bool> CanConnectAsync(int port, TimeSpan timeout, CancellationToken cancellationToken);
}

/// <summary>수신 버퍼의 가득 참 표시(BR-12). <see cref="FullCount"/>는 서비스 시작부터 가득 찬 횟수라 판정 사이의 일을 잡아 두는 데 쓴다.</summary>
public interface IQueueFullSource
{
    bool QueueFull { get; }

    long FullCount { get; }
}

/// <summary>WAL 묶음 쓰기가 3번 실패해 잃은 묶음의 누적 수와 마지막 원인(BR-13). 원인은 예외 형식 이름 또는 <c>디스크 사용률 상한</c>.</summary>
public sealed record QueueFailureMark(long Count, string LastCause);

public interface IQueueFailureSource
{
    QueueFailureMark ReadQueueFailures();
}
