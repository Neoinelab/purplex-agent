using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>SID 조회가 복구된 문서를 저장하고 기존 적용 추적기에 전달한다.</summary>
public sealed class UserSidRetryPublisher : IUserSidRetryPublisher
{
    private readonly RuleDocumentSaver _saver;
    private readonly IHookDocumentSink _sink;
    private readonly RuleFileBaseline _baseline;

    public UserSidRetryPublisher(RuleDocumentSaver saver, IHookDocumentSink sink, RuleFileBaseline baseline)
    {
        _saver = saver;
        _sink = sink;
        _baseline = baseline;
    }

    public RulePublishOutcome Publish(RuleFileContent file, HookDocument document)
    {
        var disk = _saver.DiskBytes();
        if (disk is not null && !disk.AsSpan().SequenceEqual(file.Bytes.Span) && !_baseline.Matches(disk))
        {
            return new RulePublishOutcome(false, ["규칙 파일이 바뀌어 이전 사용자 SID 재시도를 적용하지 않습니다"]);
        }

        if (disk is null || !disk.AsSpan().SequenceEqual(file.Bytes.Span))
        {
            var saved = _saver.Save(file.Bytes.ToArray(), document.UpdatedAt ?? file.Modified);
            if (!saved.Succeeded) { return new RulePublishOutcome(false, ["규칙 파일을 저장하지 못했습니다: " + saved.ExceptionType]); }
        }
        _baseline.Update(file.Bytes);
        var written = _sink.Publish(document, ApplyOrigin.PortalDeploy);
        return new RulePublishOutcome(written.Succeeded, written.Succeeded ? [] : [written.Error ?? "공유 메모리에 쓰지 못했습니다"]);
    }
}
