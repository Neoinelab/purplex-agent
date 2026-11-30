using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 멈출 때 종료 상태(또는 unregister)와 Close 프레임을 정해진 시간만 기다려 보내고 연결을 닫는다(BR-56·BR-57).
/// 제한 시간은 시계를 따른다: 종료 상태 5,000ms, Close 2,000ms.
/// </summary>
public sealed class PortalShutdown
{
    private static readonly TimeSpan NoticeLimit = TimeSpan.FromMilliseconds(5000);
    private static readonly TimeSpan CloseLimit = TimeSpan.FromMilliseconds(2000);
    private const int NormalClosure = 1000;

    private readonly PortalOutgoing _outgoing;
    private readonly PortalLogger _log;
    private readonly PortalSessionHolder _holder;

    public PortalShutdown(PortalOutgoing outgoing, PortalLogger log, PortalSessionHolder holder)
    {
        _outgoing = outgoing;
        _log = log;
        _holder = holder;
    }

    /// <summary>
    /// 멈추라는 요청을 낸 뒤 부른다. 연결이 없으면 연결 루프가 끝나기를 기다리지 않고 바로 돌아와 보호 경로의 멈춤이 늦어지지 않게 한다(BR-55).
    /// 연결 루프가 뒤늦게 돌려주는 세션은 그때 닫는다.
    /// </summary>
    public async Task RunAsync(Task<PortalSession?> running)
    {
        if (_holder.Current is null)
        {
            _log.Warn(PortalLogText.ShutdownNotSent(PortalFailureText.NotConnected));
            _ = DisposeLateAsync(running);
            return;
        }

        await SendAndCloseAsync(await running.ConfigureAwait(false)).ConfigureAwait(false);
    }

    private static async Task DisposeLateAsync(Task<PortalSession?> running)
    {
        var late = await running.ConfigureAwait(false);
        await DisposeIfAnyAsync(late).ConfigureAwait(false);
    }

    /// <summary>이미 끊겼으면 새로 연결하지 않고 경고만 남긴다(BR-57).</summary>
    private async Task SendAndCloseAsync(PortalSession? session)
    {
        if (session is null || !session.IsAlive)
        {
            _log.Warn(PortalLogText.ShutdownNotSent(PortalFailureText.NotConnected));
            await DisposeIfAnyAsync(session).ConfigureAwait(false);
            return;
        }

        var message = _outgoing.Shutdown(session.Identity);
        var outcome = await session.SendAsync(message.Text, NoticeLimit, CancellationToken.None).ConfigureAwait(false);
        Report(message, outcome);
        await session.TryCloseAsync(NormalClosure, "shutdown", CloseLimit).ConfigureAwait(false);
        await session.DisposeAsync().ConfigureAwait(false);
    }

    private static async Task DisposeIfAnyAsync(PortalSession? session)
    {
        if (session is not null)
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
    }

    private void Report(PortalShutdownMessage message, PortalSendOutcome outcome)
    {
        if (outcome.Status == PortalSendStatus.Sent)
        {
            _log.Info(message.IsUnregister ? PortalLogText.UnregisterSent : PortalLogText.ShutdownOffSent);
            return;
        }

        var cause = outcome.Status == PortalSendStatus.TimedOut ? PortalFailureText.ShutdownTimeout : PortalFailureText.Describe(outcome.Failure!);
        _log.Warn(message.IsUnregister ? PortalLogText.UnregisterFailed(cause) : PortalLogText.ShutdownNotSent(cause));
    }
}
