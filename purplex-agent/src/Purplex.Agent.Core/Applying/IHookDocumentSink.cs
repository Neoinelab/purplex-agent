using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Applying;

/// <summary>후킹 설정 문서를 DLL에 내보내는 입구.</summary>
public interface IHookDocumentSink
{
    SharedRuleWriteResult Publish(HookDocument document, ApplyOrigin origin);
}
