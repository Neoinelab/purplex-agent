using Google.Protobuf;
using Grpc.Core;
using Purplex.Agent.Communication.Collector;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>스트림 하나의 끝. Completed는 요청 쪽을 끝내고 응답을 기다린 것, Abandoned는 응답을 기다리지 않고 버린 것이다.</summary>
public enum MemoryStreamEnd
{
    Open,
    Completed,
    Abandoned,
}

/// <summary>노드에 쓴 메시지 하나. 순서는 모든 노드를 통틀어 쓴 순서다.</summary>
public sealed record MemoryDelivery(string Address, string Method, byte[] Message, DateTimeOffset At);

/// <summary>
/// 메모리 gRPC 호출 가짜(COLL-001 BR-79). Communication 어댑터의 연결 만들기 자리(<see cref="ICollectorLinkFactory"/>)를 대신해
/// 소켓 없이 노드 주소마다 연결 실패, 쓰기 지연, 끊김, 닫기 응답을 흉내 내고, 받은 호출 경로·메시지 바이트·연결 수를 기록한다.
/// Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class MemoryCollectorLinks : ICollectorLinkFactory
{
    private readonly object _gate = new();
    private readonly Dictionary<string, MemoryCollectorNode> _nodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CollectorLinkRequest> _requests = [];
    private readonly List<MemoryDelivery> _deliveries = [];
    private readonly TimeProvider _clock;

    public MemoryCollectorLinks(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>연결 만들기 요청(인증서 포함). 비어 있으면 어느 노드로도 연결을 시도하지 않은 것이다.</summary>
    public IReadOnlyList<CollectorLinkRequest> Requests
    {
        get { lock (_gate) { return [.. _requests]; } }
    }

    public IReadOnlyList<MemoryDelivery> Deliveries
    {
        get { lock (_gate) { return [.. _deliveries]; } }
    }

    public MemoryCollectorNode Node(string address)
    {
        lock (_gate)
        {
            if (!_nodes.TryGetValue(address, out var node))
            {
                node = new MemoryCollectorNode(address, this);
                _nodes[address] = node;
            }

            return node;
        }
    }

    public ICollectorLink Create(CollectorLinkRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_gate)
        {
            _requests.Add(request);
        }

        // 제품의 GrpcChannel.ForAddress처럼 URL이 되지 못하는 주소(예 http://10.0.80.11:3030:3030)는 연결 만들기에서 예외를 던진다(COLL-001 BR-84).
        if (!Uri.TryCreate(request.Address, UriKind.Absolute, out _))
        {
            throw new UriFormatException($"Invalid URI: {request.Address}");
        }

        var node = Node(request.Address);
        node.CountLink();
        return new MemoryLink(node);
    }

    internal DateTimeOffset Now => _clock.GetUtcNow();

    internal void Delivered(MemoryDelivery delivery)
    {
        lock (_gate)
        {
            _deliveries.Add(delivery);
        }
    }

    private sealed class MemoryLink : ICollectorLink
    {
        private readonly MemoryCollectorNode _node;

        public MemoryLink(MemoryCollectorNode node)
        {
            _node = node;
            Invoker = new MemoryInvoker(node);
        }

        public CallInvoker Invoker { get; }

        public Task ConnectAsync(CancellationToken cancellationToken) => _node.ConnectAsync(cancellationToken);

        public void Dispose() => _node.CountClosedLink();
    }

    private sealed class MemoryInvoker : CallInvoker
    {
        private readonly MemoryCollectorNode _node;

        public MemoryInvoker(MemoryCollectorNode node)
        {
            _node = node;
        }

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options)
        {
            var stream = _node.Open(method.FullName);
            var writer = new MemoryWriter<TRequest>(stream, method.RequestMarshaller, options.CancellationToken);
            var response = ResponseAsync(stream, method.ResponseMarshaller, options.CancellationToken);
            stream.Response = response;
            return new AsyncClientStreamingCall<TRequest, TResponse>(
                writer,
                response,
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => [],
                stream.Abandon);
        }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
            new(UnaryAsync(method, options.CancellationToken), Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
            throw new NotSupportedException("시험 가짜는 동기 호출을 흉내 내지 않습니다");

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
            throw new NotSupportedException("Collector 규격에 없는 호출 방식입니다");

        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) =>
            throw new NotSupportedException("Collector 규격에 없는 호출 방식입니다");

        private static async Task<TResponse> ResponseAsync<TResponse>(MemoryCollectorCall stream, Marshaller<TResponse> marshaller, CancellationToken cancellationToken)
        {
            var bytes = await stream.SummaryAsync(cancellationToken).ConfigureAwait(false);
            return marshaller.Deserializer(bytes);
        }

        private async Task<TResponse> UnaryAsync<TRequest, TResponse>(Method<TRequest, TResponse> method, CancellationToken cancellationToken)
        {
            var bytes = await _node.MembersAsync(method.FullName, cancellationToken).ConfigureAwait(false);
            return method.ResponseMarshaller.Deserializer(bytes);
        }
    }

    private sealed class MemoryWriter<T> : IClientStreamWriter<T>
    {
        private readonly MemoryCollectorCall _stream;
        private readonly Marshaller<T> _marshaller;
        private readonly CancellationToken _callToken;

        public MemoryWriter(MemoryCollectorCall stream, Marshaller<T> marshaller, CancellationToken callToken)
        {
            _stream = stream;
            _marshaller = marshaller;
            _callToken = callToken;
        }

        public WriteOptions? WriteOptions { get; set; }

        public Task WriteAsync(T message) => WriteAsync(message, CancellationToken.None);

        public Task WriteAsync(T message, CancellationToken cancellationToken) =>
            _stream.WriteAsync(_marshaller.Serializer(message), CancellationTokenSource.CreateLinkedTokenSource(_callToken, cancellationToken).Token);

        public Task CompleteAsync()
        {
            _stream.Complete();
            return Task.CompletedTask;
        }
    }
}
