namespace Purplex.Agent.Core.Rules;

/// <summary>시작 때 쓸 RPC 규칙. 빈 규칙마저 만들지 못하면 <see cref="Document"/>는 null이다.</summary>
public sealed record RpcStartupSelection(StartupRuleSource Source, string? Reason)
{
    public RpcDocument? Document { get; init; }

    /// <summary>시작 때 읽거나 검증하다 거부한 일의 경고 로그 문장. 파일 내용은 담지 않는다.</summary>
    public IReadOnlyList<string> Rejections { get; init; } = [];

    /// <summary>규칙 파일로 문서를 만들었을 때 그 파일의 바이트. 기준 바이트로 쓴다.</summary>
    public ReadOnlyMemory<byte>? FileBytes { get; init; }

    /// <summary>빈 규칙 문서를 만들지 못했을 때의 오류(RPC-001 BR-45). 없으면 null.</summary>
    public string? EmptyDocumentError { get; init; }
}
