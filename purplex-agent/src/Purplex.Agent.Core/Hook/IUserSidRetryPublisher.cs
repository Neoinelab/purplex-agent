using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Hook;

/// <summary>복구한 문서를 보관한 뒤 DLL에 전달한다. 저장 실패는 기존 정책을 유지한다.</summary>
public interface IUserSidRetryPublisher
{
    RulePublishOutcome Publish(RuleFileContent file, HookDocument document);
}
