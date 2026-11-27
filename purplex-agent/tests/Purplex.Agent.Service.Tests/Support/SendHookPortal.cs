using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Fakes.Portal;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 메모리 모의 포털을 감싸 보내기 직전에 시험이 정한 일을 하게 하는 연결자(PORTAL-003 시험). 보낸 글자를 보고 늦추거나, 연결을 끊거나,
/// 파일에 줄을 더하는 일을 "받은 순간"에 한다. 겹친 보내기도 지켜본다. 연결 기록은 감싼 메모리 모의 포털에 그대로 남는다.
/// </summary>
public sealed class SendHookPortal : IPortalConnector
{
    private readonly MemoryPortal _inner;

    public SendHookPortal(MemoryPortal inner)
    {
        _inner = inner;
    }

    /// <summary>보낼 글자와 취소 토큰을 받는다. 끝나지 않는 작업을 돌려주면 그 보내기는 취소될 때까지 끝나지 않는다.</summary>
    public Func<string, CancellationToken, Task>? BeforeSend { get; set; }

    public bool Overlapped { get; private set; }

    public async Task<IPortalConnection> ConnectAsync(PortalConnectRequest request, CancellationToken cancellationToken)
    {
        var connection = await _inner.ConnectAsync(request, cancellationToken).ConfigureAwait(false);
        return new HookedConnection(connection, this);
    }

    private sealed class HookedConnection : IPortalConnection
    {
        private readonly IPortalConnection _inner;
        private readonly SendHookPortal _owner;
        private int _inFlight;

        public HookedConnection(IPortalConnection inner, SendHookPortal owner)
        {
            _inner = inner;
            _owner = owner;
        }

        public async Task SendTextAsync(string text, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _inFlight) > 1)
            {
                _owner.Overlapped = true;
            }

            try
            {
                if (_owner.BeforeSend is { } hook)
                {
                    await hook(text, cancellationToken).ConfigureAwait(false);
                }

                await _inner.SendTextAsync(text, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }

        public Task<PortalFragment> ReceiveAsync(CancellationToken cancellationToken) => _inner.ReceiveAsync(cancellationToken);

        public Task CloseAsync(int code, string description, CancellationToken cancellationToken) =>
            _inner.CloseAsync(code, description, cancellationToken);

        public ValueTask DisposeAsync() => _inner.DisposeAsync();
    }
}
