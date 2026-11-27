using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 연결하고, 끊기면 기다렸다가 다시 연결하는 일을 멈출 때까지 되풀이한다(BR-17~BR-24). 횟수 제한은 없다(BR-22).
/// 멈추면 살아 있는 세션을 닫지 않고 돌려준다. 종료 상태를 보내는 일은 멈춤 순서가 맡는다(BR-56).
/// </summary>
public sealed class PortalConnectionLoop
{
    private readonly PortalDialer _dialer;
    private readonly PortalRetryPolicy _retry;
    private readonly PortalSessionRunner _runner;

    public PortalConnectionLoop(PortalDialer dialer, PortalRetryPolicy retry, PortalSessionRunner runner)
    {
        _dialer = dialer;
        _retry = retry;
        _runner = runner;
    }

    public async Task<PortalSession?> RunAsync(CancellationToken stop)
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var live = await GuardedOnceAsync(stop).ConfigureAwait(false);
                if (live is not null)
                {
                    return live;
                }
            }

            return null;
        }
        catch (Exception) when (stop.IsCancellationRequested)
        {
            return null;
        }
    }


    /// <summary>예상하지 못한 오류도 이 시도의 실패로 남기고 다시 연결한다. 루프가 조용히 끝나면 포털이 영영 돌아오지 않는다(BR-22).</summary>
    private async Task<PortalSession?> GuardedOnceAsync(CancellationToken stop)
    {
        try
        {
            return await ConnectOnceAsync(stop).ConfigureAwait(false);
        }
        catch (Exception exception) when (!stop.IsCancellationRequested)
        {
            // 멈춤이 아닌 취소도 연결 실패로 본다. 멈춤 신호가 있을 때만 루프를 끝낸다(BR-22).
            using var wait = _retry.ArmBeforeAttempt(stop);
            _runner.ReportFailure(PortalFailureText.Describe(exception), _retry.NoteFailure(), wait.Delay);
            await wait.Waiting.ConfigureAwait(false);
            return null;
        }
    }

    /// <summary>
    /// 한 번 연결해 끊길 때까지 돌린다. 멈춰서 끝났으면 살아 있는 세션을, 끊겼으면 다음 대기를 마치고 null을 돌려준다.
    /// 실패 뒤 대기는 시도 전에 켜 둔다. 시도가 실패한 순간부터 켜면 그 사이 시계가 움직여 대기가 밀린다.
    /// </summary>
    private async Task<PortalSession?> ConnectOnceAsync(CancellationToken stop)
    {
        _runner.ReportAttempt();
        using var failureWait = _retry.ArmBeforeAttempt(stop);
        var dial = await _dialer.DialAsync(stop).ConfigureAwait(false);
        if (dial.Connection is null)
        {
            if (dial.Failure == PortalFailureText.HandshakeTimeout)
            {
                failureWait.Restart();
            }

            _runner.ReportFailure(dial.Failure!, _retry.NoteFailure(), failureWait.Delay);
            await failureWait.Waiting.ConfigureAwait(false);
            return null;
        }

        failureWait.Dispose();
        _retry.Connected();
        var session = _runner.Begin(dial.Connection);
        var cause = await _runner.RunAsync(session, stop).ConfigureAwait(false);
        if (cause is null)
        {
            return session;
        }

        using var reconnect = _retry.ArmAfterDisconnect(stop);
        await _runner.EndAsync(session).ConfigureAwait(false);
        _runner.ReportDisconnect(cause, reconnect.Delay);
        await reconnect.Waiting.ConfigureAwait(false);
        return null;
    }
}
