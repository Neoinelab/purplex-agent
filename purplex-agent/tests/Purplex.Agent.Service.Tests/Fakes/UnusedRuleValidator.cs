using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Service.Tests.Fakes;

/// <summary>규칙 검증을 쓰지 않는 명령 시험용. 불리면 시험이 틀린 것이다.</summary>
public sealed class UnusedRuleValidator : IRuleDocumentValidator
{
    public RuleValidationResult Validate(ReadOnlySpan<byte> document, RuleKind expectedKind) =>
        throw new NotSupportedException("이 시험은 규칙 문서를 검증하지 않습니다");
}
