using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>받은 배포 하나: 종류, 규칙 문서 바이트, 요청이 온 세션.</summary>
public sealed record RuleDeployRequest(RuleDeployKind Kind, byte[] Document, PortalSession Session);

/// <summary>
/// 포털 배포 하나를 처리한다(PORTAL-002 BR-3·BR-4·BR-22). 보호 상태를 보고(M5·M6), 그 종류의 차례에 줄을 세운 뒤 다음 메시지로 보낸다.
/// 차례가 오면 배포 처리 순서를 돌리고, 끝나면 D2 또는 D3을 남기고 응답한다. 응답은 요청이 온 세션이 살아 있을 때만 보낸다.
/// </summary>
public sealed class RuleDeployService
{
    private readonly RuleDeployWaiting _queue;
    private readonly RuleDeployers _deployers;
    private readonly PortalReplies _replies;

    public RuleDeployService(RuleDeployWaiting queue, RuleDeployers deployers, PortalReplies replies)
    {
        _queue = queue;
        _deployers = deployers;
        _replies = replies;
    }

    /// <summary>줄 서기까지는 부른 순서대로 이 호출 안에서 끝나고, 처리는 배경에서 이어진다. 돌려주는 작업은 처리가 끝나면 완료된다.</summary>
    public Task BeginAsync(RuleDeployRequest request, CancellationToken stop)
    {
        var early = EarlyRefusal(request.Kind);
        return early is not null ? AnswerAsync(request, early, stop) : RunQueuedAsync(request, stop);
    }

    private RuleResponse? EarlyRefusal(RuleDeployKind kind)
    {
        var turn = _queue.For(kind);
        if (!turn.Enabled)
        {
            return RuleResponses.ProtectionOff(kind, turn.Mode);
        }

        return turn.Failure is { } cause ? RuleResponses.NotStarted(kind, cause) : null;
    }

    private async Task RunQueuedAsync(RuleDeployRequest request, CancellationToken stop)
    {
        RuleResponse? response;
        try
        {
            var entry = await _queue.EnterWithLimitAsync(request.Kind, stop).ConfigureAwait(false);
            response = entry.TimedOut ? RuleResponses.QueueTimeout(request.Kind) : await RunTurnAsync(request, entry.Lease!, stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return;
        }

        if (response is not null)
        {
            await AnswerAsync(request, response, stop).ConfigureAwait(false);
        }
    }

    private async Task<RuleResponse?> RunTurnAsync(RuleDeployRequest request, RuleTurnLease lease, CancellationToken stop)
    {
        using (lease)
        {
            try
            {
                var early = EarlyRefusal(request.Kind);
                var job = new RuleDeployJob(request.Kind, request.Document, _queue.Now);
                return early ?? await _deployers.For(request.Kind)!.Pipeline.RunAsync(job, stop).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // 응답이 없으면 포털이 끝없이 기다리므로 예상하지 못한 예외도 실패 응답 M21로 알린다(BR-11).
                _replies.Log.Error(PortalRuleLogText.Unexpected(request.Kind, exception));
                return RuleResponses.Unexpected(exception.GetType().Name);
            }
        }
    }

    /// <summary>응답 하나를 로그(D2·D3·D4)와 함께 내보낸다. 요청이 온 세션이 끊겼으면 로그만 남긴다.</summary>
    public async Task AnswerAsync(RuleDeployRequest request, RuleResponse response, CancellationToken stop)
    {
        foreach (var error in response.ValidationErrors)
        {
            _replies.Log.Warn(PortalRuleLogText.ValidationError(error));
        }

        if (response.Success)
        {
            _replies.Log.Info(PortalRuleLogText.Finished(request.Kind, response.Message));
        }
        else
        {
            _replies.Log.Warn(PortalRuleLogText.DeployFailed(request.Kind, response.Message));
        }

        await _replies.SendAsync(request.Session, new PortalReply(MessageTypeOf(request.Kind), response.Payload), stop).ConfigureAwait(false);
    }

    private static string MessageTypeOf(RuleDeployKind kind) => kind == RuleDeployKind.Ldap ? "ldap_config_push" : "rpc_config_push";
}
