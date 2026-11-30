using Grpc.Core;
using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Communication.Collector;

/// <summary>예외를 원인 글자로 바꾼다: gRPC 상태 오류는 C7, 그 밖은 C8(COLL-001 4.7절).</summary>
internal static class CollectorFailureText
{
    public static string Of(Exception exception) =>
        exception is RpcException rpc
            ? CollectorCause.GrpcStatus(rpc.StatusCode.ToString(), rpc.Status.Detail)
            : CollectorCause.Unexpected(exception);
}
