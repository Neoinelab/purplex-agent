using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>한 연결의 일생. 세션을 만들고 register를 보낸 뒤 끊기거나 멈출 때까지 받기를 돌린다(BR-17).</summary>
public sealed class PortalSessionRunner
{
    private readonly PortalSessionHolder _holder;
    private readonly PortalMessageHandler _handler;
    private readonly PortalConnectionNotes _notes;

    public PortalSessionRunner(PortalSessionHolder holder, PortalMessageHandler handler, PortalConnectionNotes notes)
    {
        _holder = holder;
        _handler = handler;
        _notes = notes;
    }

    public PortalSession Begin(IPortalConnection connection)
    {
        var session = _holder.Open(connection);
        _notes.HandshakeSucceeded();
        return session;
    }

    /// <summary>끊긴 원인을 돌려준다. 서비스가 멈춰서 끝났으면 null이고 세션은 살아 있다.</summary>
    public async Task<string?> RunAsync(PortalSession session, CancellationToken stop)
    {
        if (await session.SendOrFailAsync(PortalMessages.Register(session.Identity), stop).ConfigureAwait(false))
        {
            _notes.Registered(session.Identity);
            await _handler.RunAsync(session, stop).ConfigureAwait(false);
        }

        return session.LostCause;
    }

    public async Task EndAsync(PortalSession session)
    {
        _holder.Clear();
        await session.DisposeAsync().ConfigureAwait(false);
    }

    public void ReportAttempt() => _notes.Attempting();

    public void ReportFailure(string cause, int consecutiveFailures, TimeSpan delay) => _notes.AttemptFailed(cause, consecutiveFailures, delay);

    public void ReportDisconnect(string cause, TimeSpan delay) => _notes.Disconnected(cause, delay);
}
