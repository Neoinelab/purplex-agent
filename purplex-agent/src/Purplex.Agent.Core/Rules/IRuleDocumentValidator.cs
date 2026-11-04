namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 문서 검증 포트. 규칙 판정은 네이티브 DLL의 책임이라 구현은 바깥 프로젝트에 둔다.</summary>
public interface IRuleDocumentValidator
{
    /// <summary>문서를 검증한다. DLL을 쓸 수 없거나 호출이 실패하면 <see cref="RulesLibraryException"/>.</summary>
    RuleValidationResult Validate(ReadOnlySpan<byte> document, RuleKind expectedKind);
}
