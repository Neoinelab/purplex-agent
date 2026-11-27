using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>문서를 내보낸 결과: 공유 메모리 쓰기 오류가 있거나, 응답이 있거나, 둘 다 없다(서비스가 멈춰 그만둠).</summary>
public sealed record LdapPublishResult(string? WriteError, RuleResponse? Response);

/// <summary>
/// LDAP 문서를 출처 "포털 배포"로 내보내고 DLL의 결과를 기다린다(PORTAL-002 BR-12·BR-13). 내보내기 전에 결과 자리를 잡아
/// 곧바로 온 보고를 놓치지 않는다. 시간 초과는 적용 추적기가 시계로 정하고 여기서는 그 결과를 응답으로 바꾼다.
/// </summary>
public sealed class LdapApplyWait
{
    private readonly IHookDocumentSink _sink;
    private readonly ApplyOutcomeRelay _relay;
    private readonly AgentSettings _settings;

    public LdapApplyWait(IHookDocumentSink sink, ApplyOutcomeRelay relay, AgentSettings settings)
    {
        _sink = sink;
        _relay = relay;
        _settings = settings;
    }

    public async Task<LdapPublishResult> PublishAsync(HookDocument document, CancellationToken stop)
    {
        var mark = _relay.Mark();
        var written = _sink.Publish(document, ApplyOrigin.PortalDeploy);
        if (!written.Succeeded)
        {
            return new LdapPublishResult(written.Error ?? "공유 메모리에 쓰지 못했습니다", null);
        }

        if (stop.IsCancellationRequested)
        {
            return new LdapPublishResult(null, null);
        }

        if (!_relay.Connected)
        {
            return new LdapPublishResult(null, RuleResponses.DllNotConnected());
        }

        try
        {
            var found = await _relay.WaitAsync(mark, stop).ConfigureAwait(false);
            return new LdapPublishResult(null, ToResponse(found));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return new LdapPublishResult(null, null);
        }
    }

    private RuleResponse ToResponse(ApplyRelayEvent found)
    {
        if (found.Outcome is not { } outcome)
        {
            return RuleResponses.DllNotConnected();
        }

        return outcome.Result switch
        {
            ApplyResult.Confirmed => RuleResponses.Applied(RuleDeployKind.Ldap),
            ApplyResult.Rejected => RuleResponses.DllRejected(found.RejectReason, outcome.Notes),
            ApplyResult.TimedOut => RuleResponses.DllTimedOut(_settings.LdapRuleApplyTimeoutSec, outcome.Notes),
            _ => RuleResponses.DllMismatch(),
        };
    }
}

/// <summary>LDAP 배포의 내보내기: 후킹 설정 문서를 만들어 쓰고 DLL 결과를 기다린다. 쓰기가 실패하면 방금 저장한 파일을 되돌린다(BR-16).</summary>
public sealed class LdapRuleDelivery : IRuleDelivery
{
    private readonly HookDocumentFactory _factory;
    private readonly LdapApplyWait _wait;
    private readonly RuleDocumentSaver _saver;

    public LdapRuleDelivery(HookDocumentFactory factory, LdapApplyWait wait, RuleDocumentSaver saver)
    {
        _factory = factory;
        _wait = wait;
        _saver = saver;
    }

    public async Task<RuleResponse?> DeliverAsync(RuleFileContent file, CancellationToken cancellationToken)
    {
        var created = _factory.Create(file);
        if (created.Document is null)
        {
            return RuleResponses.ValidationFailed(created.Errors);
        }

        var result = await _wait.PublishAsync(created.Document, cancellationToken).ConfigureAwait(false);
        return result.WriteError is { } error ? RuleResponses.SharedMemoryFailed(error, _saver.Restore()) : result.Response;
    }
}
