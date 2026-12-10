namespace Purplex.Agent.Core.Rules;

/// <summary>공유 메모리에 쓸 RPC 문서. 정규화된 RpcRuleSet 그 자체이므로 문서 해시와 규칙 묶음 해시가 같다(RPC-001 BR-9). 해시는 16자리 소문자 16진수 글자다.</summary>
public sealed record RpcDocument(ReadOnlyMemory<byte> Bytes, string Hash, int RuleCount)
{
    /// <summary>규칙 문서 metadata의 버전. 없으면 null이다.</summary>
    public string? Version { get; init; }

    /// <summary>정규화한 문서의 갱신 시각.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }
}
