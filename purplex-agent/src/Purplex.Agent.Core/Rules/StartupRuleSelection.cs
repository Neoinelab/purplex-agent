using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Rules;

/// <summary>시작 때 쓸 규칙. 빈 규칙마저 후킹 문서로 만들지 못하면 <see cref="Document"/>는 null이다.</summary>
public sealed record StartupRuleSelection(StartupRuleSource Source, string? Reason)
{
    public HookDocument? Document { get; init; }

    /// <summary>시작 때 읽거나 검증하다 거부한 일의 경고 로그 문장(BR-23). 파일 내용은 담지 않는다.</summary>
    public IReadOnlyList<string> Rejections { get; init; } = [];

    /// <summary>규칙 파일로 문서를 만들었을 때 그 파일의 바이트. 기준 바이트로 쓴다(BR-25).</summary>
    public ReadOnlyMemory<byte>? FileBytes { get; init; }

    /// <summary>빈 규칙 문서를 함수 위치가 아닌 이유로 만들지 못했을 때의 오류(BR-22). 없으면 null.</summary>
    public string? EmptyDocumentError { get; init; }

    /// <summary>함수 위치를 구하지 못해 문서를 만들지 못했는지. 주입 자리 사유의 원인을 가를 때 쓴다(LDAP-002 BR-54).</summary>
    public bool OffsetsUnavailable { get; init; }
}
