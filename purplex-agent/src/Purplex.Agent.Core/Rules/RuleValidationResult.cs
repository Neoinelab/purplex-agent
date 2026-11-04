namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 문서 판정. 오류 문자열은 DLL이 만든 것을 바꾸지 않고 옮긴다.</summary>
public sealed record RuleValidationResult(bool Accepted, IReadOnlyList<string> Errors);
