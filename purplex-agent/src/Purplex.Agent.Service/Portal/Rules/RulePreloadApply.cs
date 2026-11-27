using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>
/// 받은 선적재 문서를 포털 배포와 같은 처리로 적용한다(PORTAL-002 BR-41). 그 종류의 차례(시작 때 적용 다음)를 기다리고,
/// 결과는 포털에 답하지 않고 로그로만 남긴다. 디스크 파일과 바이트가 같으면 아무것도 쓰지 않는다. 서비스가 멈추면 버린다.
/// </summary>
public sealed class RulePreloadApply
{
    private const string OverLimitError = "문서: 크기가 상한 1048576바이트를 넘었습니다";

    private readonly RuleDeployWaiting _queue;
    private readonly RuleDeployers _deployers;
    private readonly PortalReplies _replies;

    public RulePreloadApply(RuleDeployWaiting queue, RuleDeployers deployers, PortalReplies replies)
    {
        _queue = queue;
        _deployers = deployers;
        _replies = replies;
    }

    /// <summary>줄 서기부터 끝까지 한 작업으로 돈다. 호출한 쪽은 기다리지 않는다.</summary>
    public async Task ApplyAsync(RulePreloaded loaded, CancellationToken stop)
    {
        try
        {
            using var lease = await _queue.EnterAsync(loaded.Kind, stop).ConfigureAwait(false);
            var response = await DecideAsync(loaded, stop).ConfigureAwait(false);
            if (response is not null)
            {
                Report(loaded.Kind, response);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // 서비스가 멈추는 중이다. 로그를 남기지 않는다.
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _replies.Log.Error(PortalRuleLogText.Unexpected(loaded.Kind, exception));
        }
    }

    private async Task<RuleResponse?> DecideAsync(RulePreloaded loaded, CancellationToken stop)
    {
        var turn = _queue.For(loaded.Kind);
        if (turn.Failure is { } cause)
        {
            return RuleResponses.NotStarted(loaded.Kind, cause);
        }

        if (loaded.OverLimit)
        {
            return RuleResponses.ValidationFailed([OverLimitError]);
        }

        if (_deployers.For(loaded.Kind) is not { } deploy)
        {
            return null;
        }

        if (deploy.Saver.DiskBytes() is { } disk && disk.AsSpan().SequenceEqual(loaded.Body))
        {
            _replies.Log.Info(PortalRuleLogText.PreloadSame(loaded.Kind));
            return null;
        }

        return await deploy.Pipeline.RunAsync(new RuleDeployJob(loaded.Kind, loaded.Body, loaded.ReceivedAt), stop).ConfigureAwait(false);
    }

    private void Report(RuleDeployKind kind, RuleResponse response)
    {
        foreach (var error in response.ValidationErrors)
        {
            _replies.Log.Warn(PortalRuleLogText.ValidationError(error));
        }

        if (response.Success)
        {
            _replies.Log.Info(PortalRuleLogText.PreloadApplied(kind, response.Message));
        }
        else
        {
            _replies.Log.Warn(PortalRuleLogText.PreloadNotApplied(kind, response.Message));
        }
    }
}
