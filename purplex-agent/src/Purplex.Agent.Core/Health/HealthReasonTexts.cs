namespace Purplex.Agent.Core.Health;

/// <summary>판정이 켜는 새 사유 여섯 개의 글자(BR-1, 한 번 정하면 바꾸지 않는다).</summary>
public static class HealthReasonTexts
{
    public const string DiskLimitCause = "디스크 사용률 상한";
    public const string LsassMissing = "AD server down: LSASS process not found";
    public const string Port445Unreachable = "AD server down: port 445 unreachable";
    public const string LdapQueueFull = "Queue full 상태로 데이터 전송 불가";
    public const string RpcQueueFull = "RPC Queue full 상태로 데이터 전송 불가";

    /// <summary>예외 메시지는 넣지 않는다. 경로가 들어 있고 실패마다 글자가 바뀌어 사유 변경 로그가 쌓이기 때문이다(BR-13).</summary>
    public static string QueueFailure(string channel, string cause) => $"{channel} queue failure: WAL에 쓰지 못했습니다 ({cause})";
}
