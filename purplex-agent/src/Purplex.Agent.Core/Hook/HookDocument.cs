namespace Purplex.Agent.Core.Hook;

/// <summary>공유 메모리에 쓸 후킹 설정 문서와 그 해시. 해시는 16자리 소문자 16진수 글자다.</summary>
public sealed record HookDocument(ReadOnlyMemory<byte> Bytes, string DocumentHash, string RulesetHash, int RuleCount)
{
    public string? Version { get; init; }

    public DateTimeOffset? UpdatedAt { get; init; }
}
