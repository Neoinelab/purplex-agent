namespace Purplex.Agent.Core.SharedMemory;

/// <summary>문서 쓰기 결과. 실패하면 <see cref="Sequence"/>는 0이다.</summary>
public sealed record SharedRuleWriteResult(bool Succeeded, ulong Sequence, string? Error)
{
    /// <summary>성공했지만 알려 둘 일이 있을 때의 문구. 일련번호 공개 뒤 변경 알림만 실패한 경우다(BR-6).</summary>
    public string? Warning { get; init; }
}
