namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>적용 결과가 닿는 두 파일 저장소를 역할별로 묶은 값(규칙 파일 복원, 적용 이력).</summary>
public sealed record ApplyFileTargets(RuleFileStore Rules, RuleApplyHistoryStore History);
