namespace Purplex.Agent.Core.Hook;

/// <summary>규칙 파일 바이트를 후킹 설정 문서로 바꾼 결과. 실패하면 <see cref="Document"/>는 null이다.</summary>
public sealed record HookDocumentOutcome(HookDocument? Document, IReadOnlyList<string> Errors)
{
    public bool UserSidFailure { get; init; }

    public bool UserSidNameNotFound { get; init; }
    /// <summary>함수 위치를 구하지 못해 실패한 경우. 규칙 파일이 깨진 것과 구분해야 하므로 따로 표시한다(BR-58).</summary>
    public bool OffsetsUnavailable { get; init; }

    public static HookDocumentOutcome Failure(IReadOnlyList<string> errors) => new(null, errors);
}
