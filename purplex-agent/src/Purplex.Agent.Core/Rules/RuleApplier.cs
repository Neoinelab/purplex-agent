using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 파일 하나를 후킹 설정 문서로 바꿔 내보낸다. 바꾸지 못하면 아무것도 내보내지 않는다.</summary>
public sealed class RuleApplier : IRuleApplier
{
    private readonly HookDocumentFactory _factory;
    private readonly IHookDocumentSink _sink;

    public RuleApplier(HookDocumentFactory factory, IHookDocumentSink sink)
    {
        _factory = factory;
        _sink = sink;
    }

    public RulePublishOutcome Apply(RuleFileContent file, ApplyOrigin origin)
    {
        var outcome = _factory.Create(file);
        if (outcome.Document is null)
        {
            return new RulePublishOutcome(false, outcome.Errors);
        }

        var written = _sink.Publish(outcome.Document, origin);
        return written.Succeeded
            ? new RulePublishOutcome(true, [])
            : new RulePublishOutcome(false, [written.Error ?? "공유 메모리에 쓰지 못했습니다"]) { Logged = true };
    }
}
