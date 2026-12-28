using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// RPC 파이프 서버를 설정한 수만큼 함께 돌린다(RPC-001 BR-29). 서버마다 인스턴스, 줄 나누기, 10초 재시도를 따로 가져
/// 두 프로세스의 조각이 섞이지 않고 한 서버의 실패가 다른 서버를 막지 않는다. 서버 흐름과 재시도는 LDAP 서버를 그대로 쓴다.
/// </summary>
public sealed class RpcPipeServers
{
    private readonly IRpcPipePort _port;
    private readonly IRpcConnectionSource _source;
    private readonly RpcPipeServerOptions _options;
    private readonly RpcConnectionCapacity _capacity;
    private readonly TaskCompletionSource _firstCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public RpcPipeServers(IRpcPipePort port, IRpcConnectionSource source, RpcPipeServerOptions options)
    {
        _port = port;
        _source = source;
        _options = options;
        _capacity = new RpcConnectionCapacity(options);
    }

    public bool HasCreated => _firstCreated.Task.IsCompletedSuccessfully;

    /// <summary>취소하면 모든 서버가 끝난 뒤 돌아온다.</summary>
    public Task RunAsync(CancellationToken cancellationToken)
    {
        var running = Enumerable.Range(0, _options.MaxInstances)
            .Select(_ => CreateServer().RunAsync(cancellationToken))
            .ToArray();
        return Task.WhenAll(running);
    }

    private EventPipeServer CreateServer()
    {
        var router = new RpcLineRouter(_source);
        var port = new RpcInstancePort(_port, _options, router) { FirstCreated = _firstCreated };
        return new EventPipeServer(port, _capacity.Watch(router), _options.Clock);
    }

    private sealed class RpcInstancePort : IEventPipePort
    {
        private readonly IRpcPipePort _inner;
        private readonly RpcPipeServerOptions _options;
        private readonly RpcLineRouter _router;

        public required TaskCompletionSource FirstCreated { private get; init; }

        public RpcInstancePort(IRpcPipePort inner, RpcPipeServerOptions options, RpcLineRouter router)
        {
            _inner = inner;
            _options = options;
            _router = router;
        }

        public IEventPipeListener Create()
        {
            var listener = new PidCheckedListener(_inner.Create(_options.Profile.Names.PipeName, _options.MaxInstances), _router, _options.Log);
            FirstCreated.TrySetResult();
            return listener;
        }
    }
}
