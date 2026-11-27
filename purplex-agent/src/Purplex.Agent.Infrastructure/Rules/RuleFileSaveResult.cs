namespace Purplex.Agent.Infrastructure.Rules;

public sealed record RuleFileSaveResult(bool Succeeded, string? Error)
{
    /// <summary>저장에 실패했을 때의 예외 형식 이름. 포털 응답이 메시지 대신 형식만 싣는다(PORTAL-002 M11).</summary>
    public string? ExceptionType { get; init; }
}
