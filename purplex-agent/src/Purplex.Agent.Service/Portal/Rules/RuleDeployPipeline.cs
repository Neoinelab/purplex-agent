using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>배포 하나: 종류, 받은 문서 바이트, 받은 시각.</summary>
public sealed record RuleDeployJob(RuleDeployKind Kind, byte[] Document, DateTimeOffset Received);

/// <summary>검증과 저장을 마친 문서를 DLL 쪽으로 내보내고 결과를 응답으로 바꾸는 일. 서비스가 멈추면 null이다(응답하지 않음).</summary>
public interface IRuleDelivery
{
    void Deliver(RuleFileContent file, RuleCheckResult check, CancellationToken cancellationToken);
}

/// <summary>
/// 배포 처리 순서(PORTAL-002 BR-5~BR-8): 검증·정규화, 규칙 파일 저장, 내보내기. 앞 단계가 실패하면 뒤 단계는 하지 않는다.
/// 서비스가 멈추기 시작했으면 저장 전에는 그만두고(null), 저장한 뒤에는 내보내기까지 마친다(BR-29).
/// </summary>
public sealed class RuleDeployPipeline
{
    private readonly RuleDocumentCheck _check;
    private readonly RuleDocumentSaver _saver;
    private readonly IRuleDelivery _delivery;

    public RuleDeployPipeline(RuleDocumentCheck check, RuleDocumentSaver saver, IRuleDelivery delivery)
    {
        _check = check;
        _saver = saver;
        _delivery = delivery;
    }

    public Task<RuleResponse?> RunAsync(RuleDeployJob job, CancellationToken stop) => Task.FromResult(Run(job, stop));

    private RuleResponse? Run(RuleDeployJob job, CancellationToken stop)
    {
        var file = new RuleFileContent(job.Document, WholeSecond(job.Received));
        var checkResult = _check.Check(file);
        if (checkResult.OffsetsUnavailable)
        {
            return RuleResponses.NotStarted(job.Kind, RuleStartFailure.OffsetsUnavailable);
        }

        if (checkResult.Errors.Count > 0)
        {
            return RuleResponses.ValidationFailed(checkResult.Errors);
        }

        if (stop.IsCancellationRequested)
        {
            return null;
        }

        var saved = _saver.Save(job.Document, checkResult.UpdatedAt ?? file.Modified);
        if (!saved.Succeeded)
        {
            return RuleResponses.SaveFailed(saved.ExceptionType ?? nameof(IOException));
        }

        // 응답은 저장 결과만 알린다. DLL 적용 여부는 포털이 조회의 ruleUpdated로 확인한다(BR-12).
        _delivery.Deliver(file, checkResult, stop);
        return RuleResponses.Applied(job.Kind);
    }

    /// <summary>기본 갱신 시각은 받은 시각의 초 아래를 버린 값이다(BR-9).</summary>
    private static DateTimeOffset WholeSecond(DateTimeOffset received) =>
        new(received.UtcDateTime.Ticks - (received.UtcDateTime.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
}

/// <summary>한 종류의 배포에 필요한 둘: 처리 순서와, 저장 부품(선적재가 디스크 파일과 비교할 때 씀).</summary>
public sealed record RuleKindDeploy(RuleDeployPipeline Pipeline, RuleDocumentSaver Saver);

/// <summary>종류별 배포 부품. 그 종류의 보호 부품이 조립되지 않은 호스트에서는 null이다(그 종류는 M5·M6으로 거절된다).</summary>
public sealed class RuleDeployers
{
    public RuleDeployers(RuleKindDeploy? ldap, RuleKindDeploy? rpc)
    {
        Ldap = ldap;
        Rpc = rpc;
    }

    public RuleKindDeploy? Ldap { get; }

    public RuleKindDeploy? Rpc { get; }

    public RuleKindDeploy? For(RuleDeployKind kind) => kind == RuleDeployKind.Ldap ? Ldap : Rpc;
}
