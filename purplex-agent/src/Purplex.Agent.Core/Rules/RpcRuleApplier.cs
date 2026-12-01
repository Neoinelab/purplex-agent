using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 규칙 파일 하나를 RPC 문서로 바꿔 RPC 공유 메모리에 쓴다. 바꾸지 못하면 아무것도 쓰지 않는다.
/// 쓰기 결과는 적용 추적기에 알려 상태 사유와 현재 문서를 정한다. LDAP과 달리 대기·시간 초과·되돌리기가 없다(RPC-001 BR-47).
/// </summary>
public sealed class RpcRuleApplier : IRuleApplier
{
    private readonly RpcDocumentFactory _factory;
    private readonly ISharedRuleWriter _writer;
    private readonly RpcApplyTracker _tracker;

    public RpcRuleApplier(RpcDocumentFactory factory, ISharedRuleWriter writer, RpcApplyTracker tracker)
    {
        _factory = factory;
        _writer = writer;
        _tracker = tracker;
    }

    /// <summary>출처는 쓰는 방법에 영향이 없다. 시작·편집·배포 모두 같은 길로 쓴다.</summary>
    public RulePublishOutcome Apply(RuleFileContent file, ApplyOrigin origin)
    {
        var outcome = _factory.Create(file);
        return outcome.Document is null ? new RulePublishOutcome(false, outcome.Errors) : Write(outcome.Document);
    }

    /// <summary>시작 때 고른 규칙을 쓴다. 문서가 없으면(빈 규칙 실패) 아무것도 쓰지 않는다. 사유는 선택 단계가 이미 켰다.</summary>
    public RulePublishOutcome ApplyStartup(RpcStartupSelection selection)
    {
        if (selection.Document is null)
        {
            return new RulePublishOutcome(false, [selection.EmptyDocumentError ?? RpcStartupSelector.EmptyDocumentFailure]);
        }

        return Write(selection.Document);
    }

    private RulePublishOutcome Write(RpcDocument document)
    {
        var written = _writer.Write(document.Bytes.Span);
        if (!written.Succeeded)
        {
            var error = written.Error ?? "공유 메모리에 쓰지 못했습니다";
            _tracker.WriteFailed(error);
            return new RulePublishOutcome(false, [error]) { Logged = true };
        }

        if (written.Warning is not null)
        {
            _tracker.WriteWarned(written.Warning);
        }

        _tracker.DocumentWritten(new RpcPublishedDocument(written.Sequence, document.Hash, document.RuleCount) { Version = document.Version });
        return new RulePublishOutcome(true, []);
    }
}
