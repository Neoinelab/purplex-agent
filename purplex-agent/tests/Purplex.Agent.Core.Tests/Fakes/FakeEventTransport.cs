using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>Collector 전송 창구 대역. 받은 이벤트를 기록하고, 첫 이벤트에서 실패·예외·멈춤을 흉내 낼 수 있다.</summary>
public sealed class FakeEventTransport : IEventTransport
{
    private readonly object _gate = new();
    private readonly List<NormalizedEvent> _received = [];
    private readonly TaskCompletionSource _gateOpen = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _firstDone;

    public FirstCallBehavior OnFirstCall { get; init; } = FirstCallBehavior.Succeed;

    public IReadOnlyList<NormalizedEvent> Received
    {
        get
        {
            lock (_gate)
            {
                return [.. _received];
            }
        }
    }

    /// <summary>첫 호출이 멈춰 있는 동안 켜진다.</summary>
    public ManualResetEventSlim Blocked { get; } = new(false);

    public void Unblock() => _gateOpen.TrySetResult();

    public Task<SendResult> SendStoredAsync(NormalizedEvent item, CancellationToken cancellationToken) => SendAsync(item, cancellationToken);

    public async Task<SendResult> SendAsync(NormalizedEvent item, CancellationToken cancellationToken)
    {
        bool first;
        lock (_gate)
        {
            _received.Add(item);
            first = !_firstDone;
            _firstDone = true;
        }

        if (!first)
        {
            return SendResult.Sent;
        }

        switch (OnFirstCall)
        {
            case FirstCallBehavior.ReturnFailure:
                return SendResult.Retryable("가짜 실패");
            case FirstCallBehavior.ReturnUnsendable:
                return SendResult.Unsendable("메시지가 상한 4194304바이트를 넘음 (4194305바이트)");
            case FirstCallBehavior.Throw:
                throw new InvalidOperationException("Fake 전송 예외");
            case FirstCallBehavior.BlockUntilUnblocked:
                Blocked.Set();
                await _gateOpen.Task;
                return SendResult.Sent;
            default:
                return SendResult.Sent;
        }
    }

    public enum FirstCallBehavior
    {
        Succeed,
        ReturnFailure,
        ReturnUnsendable,
        Throw,
        BlockUntilUnblocked,
    }
}
