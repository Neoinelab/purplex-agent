namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 문서 정규화 포트. 정규화 판정은 네이티브 DLL의 책임이라 구현은 바깥 프로젝트에 둔다.</summary>
public interface IRuleNormalizer
{
    RuleNormalizationResult Normalize(ReadOnlySpan<byte> document, RuleKind expectedKind, RuleNormalizationContext context);
}
