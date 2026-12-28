namespace Purplex.Agent.Core.Wal;

/// <summary>묶음 하나를 쓴 결과. ActiveSegment는 쓰고 난 뒤 덧붙이는 중인 세그먼트이고, Length는 그 파일의 내려 쓴 끝이다.</summary>
internal sealed record WalBatchResult
{
    public int Written { get; init; }

    public int Lost { get; init; }

    /// <summary>시도 3번이 모두 실패했다. 이벤트를 잃은 것이 아니므로 부른 쪽이 묶음을 되돌려 나중에 다시 쓴다.</summary>
    public bool Held { get; init; }

    /// <summary>실패한 시도 수(디스크 상한 포함, BR-13).</summary>
    public int Errors { get; init; }

    /// <summary>시도 3번이 모두 실패했을 때의 원인(예외 형식 이름 또는 디스크 사용률 상한). 아니면 null(HEALTH-001 BR-13).</summary>
    public string? FailureKind { get; init; }

    public long? ActiveSegment { get; init; }

    public long Length { get; init; }
}
