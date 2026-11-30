using System.Threading.Channels;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 받은 프레임을 모아 읽는 일과 읽은 메시지를 처리하는 일을 나눠 돌린다. 처리가 길어져도(조각 보내기 등) 받기가 계속되어 Close 프레임을 바로 알아챈다(PORTAL-003 BR-43).
/// 메시지는 받은 순서대로 하나씩 처리한다(PORTAL-001 BR-40). 끊김은 세션에 원인을 적어 알리고, 서비스가 멈추면 조용히 돌아간다.
/// </summary>
public sealed class PortalMessageHandler
{
    private static readonly TimeSpan CloseLimit = TimeSpan.FromSeconds(2);
    private const int MessageTooBig = 1009;

    private readonly PortalDispatchTable _table;
    private readonly PortalOutgoing _outgoing;
    private readonly PortalLogger _log;

    public PortalMessageHandler(PortalDispatchTable table, PortalOutgoing outgoing, PortalLogger log)
    {
        _table = table;
        _outgoing = outgoing;
        _log = log;
    }

    public async Task RunAsync(PortalSession session, CancellationToken stop)
    {
        var queue = Channel.CreateUnbounded<PortalReadResult>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
        var processing = Task.Run(() => ProcessAllAsync(session, queue.Reader, stop), CancellationToken.None);
        try
        {
            await ReceiveAllAsync(session, queue.Writer, stop).ConfigureAwait(false);
        }
        finally
        {
            queue.Writer.TryComplete();
        }

        await processing.ConfigureAwait(false);
    }

    private async Task ReceiveAllAsync(PortalSession session, ChannelWriter<PortalReadResult> queue, CancellationToken stop)
    {
        var assembler = new PortalFrameAssembler();
        var isText = true;
        var started = false;
        while (session.IsAlive && !stop.IsCancellationRequested)
        {
            var fragment = await ReceiveOrFailAsync(session, stop).ConfigureAwait(false);
            if (fragment is null)
            {
                return;
            }

            if (fragment.Kind == PortalFragmentKind.Close)
            {
                session.Fail(PortalFailureText.PortalClosed(fragment.CloseCode));
                return;
            }

            (isText, started) = started ? (isText, true) : (fragment.Kind == PortalFragmentKind.Text, true);
            var assembly = assembler.Add(fragment.Data, fragment.EndOfMessage);
            if (assembly.State == PortalAssemblyState.TooLarge)
            {
                await RejectTooLargeAsync(session).ConfigureAwait(false);
                return;
            }

            if (assembly.State == PortalAssemblyState.Complete)
            {
                started = false;
                queue.TryWrite(PortalReader.Read(assembly.Bytes!, isText));
            }
        }
    }

    private async Task ProcessAllAsync(PortalSession session, ChannelReader<PortalReadResult> queue, CancellationToken stop)
    {
        await foreach (var read in queue.ReadAllAsync(CancellationToken.None).ConfigureAwait(false))
        {
            if (!session.IsAlive || stop.IsCancellationRequested)
            {
                return;
            }

            await ProcessAsync(session, read, stop).ConfigureAwait(false);
        }
    }

    private static async Task<PortalFragment?> ReceiveOrFailAsync(PortalSession session, CancellationToken stop)
    {
        try
        {
            return await session.ReceiveAsync(stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            // 받기 오류는 연결이 끊긴 것이다. 원인을 적고 재연결 흐름으로 넘긴다(PORTAL-001 BR-19).
            session.Fail(PortalFailureText.ReceiveError(exception));
            return null;
        }
    }

    private async Task RejectTooLargeAsync(PortalSession session)
    {
        _log.Warn(PortalLogText.TooLarge);
        await session.TryCloseAsync(MessageTooBig, "message too big", CloseLimit).ConfigureAwait(false);
        session.Fail(PortalFailureText.MessageTooLarge);
    }

    private async Task ProcessAsync(PortalSession session, PortalReadResult read, CancellationToken stop)
    {
        if (read.Message is not { } message)
        {
            _log.Warn(read.Warning!);
            return;
        }

        PortalDispatch dispatch;
        try
        {
            dispatch = await _table.DispatchAsync(message, stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            // 처리 예외는 그 메시지만 버리고 연결은 유지한다(PORTAL-001 BR-39).
            _log.Warn(PortalLogText.HandlerFailed(message.MessageType, exception));
            return;
        }

        await RespondAsync(session, dispatch, stop).ConfigureAwait(false);
    }

    private async Task RespondAsync(PortalSession session, PortalDispatch dispatch, CancellationToken stop)
    {
        switch (dispatch.Kind)
        {
            case PortalDispatchKind.Acknowledged:
                _log.Debug(dispatch.LogLine!);
                break;
            case PortalDispatchKind.Health:
                await session.SendOrFailAsync(_outgoing.Health(session.Identity), stop).ConfigureAwait(false);
                break;
            case PortalDispatchKind.NotYetHandled or PortalDispatchKind.Unknown:
                _log.Warn(dispatch.LogLine!);
                break;
            default:
                // 붙은 처리(PORTAL-002·003)는 자기 응답을 직접 보낸다. 반환 글자는 쓰지 않는다.
                break;
        }
    }
}
