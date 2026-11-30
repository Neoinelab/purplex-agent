using Google.Protobuf;
using Grpc.Core;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Grpc;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// 클라이언트 스트리밍 호출 하나(COLL-001 BR-43). LDAP·RPC는 메시지 형식만 다르므로 호출을 여는 곳만 채널로 나누고 나머지는 한 형식으로 다룬다(A12).
/// </summary>
internal abstract class CollectorStreamCall
{
    public abstract Task<IngestSummary> ResponseAsync { get; }

    public static CollectorStreamCall Open(CallInvoker invoker, CollectorChannel channel) =>
        channel == CollectorChannel.Ldap
            ? new TypedCall<LdapEvent>(invoker.AsyncClientStreamingCall(CollectorMethods.LdapIngest, null, default))
            : new TypedCall<RpcEvent>(invoker.AsyncClientStreamingCall(CollectorMethods.RpcIngest, null, default));

    public abstract Task WriteAsync(IMessage message, CancellationToken cancellationToken);

    public abstract Task CompleteAsync();

    /// <summary>호출을 놓는다. 닫기 응답을 받은 뒤든, 기다리지 않고 버리는 것이든 마지막에 한 번 부른다.</summary>
    public abstract void Release();

    private sealed class TypedCall<T> : CollectorStreamCall
        where T : class, IMessage<T>
    {
        private readonly AsyncClientStreamingCall<T, IngestSummary> _call;

        public TypedCall(AsyncClientStreamingCall<T, IngestSummary> call)
        {
            _call = call;
        }

        public override Task<IngestSummary> ResponseAsync => _call.ResponseAsync;

        public override Task WriteAsync(IMessage message, CancellationToken cancellationToken) =>
            _call.RequestStream.WriteAsync((T)message, cancellationToken);

        public override Task CompleteAsync() => _call.RequestStream.CompleteAsync();

        public override void Release()
        {
            // 응답을 기다리지 않고 버린 호출의 응답 오류가 관찰되지 않은 예외로 남지 않게 한다.
            _ = _call.ResponseAsync.ContinueWith(static task => task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            _call.Dispose();
        }
    }
}
