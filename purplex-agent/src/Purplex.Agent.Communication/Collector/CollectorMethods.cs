using Google.Protobuf;
using Google.Protobuf.Reflection;
using Grpc.Core;
using Purplex.Agent.Grpc;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// Collector 규격의 세 호출(COLL-001 BR-10). 경로는 빌드한 서비스 정의에서 읽는다. 메시지는 바이트 배열로 바로 옮기는 마샬러를 써서
/// 어느 호출 자리(실제 HTTP/2, 시험의 메모리 호출 가짜)에서도 같은 바이트가 오가게 한다.
/// </summary>
internal static class CollectorMethods
{
    public static readonly Method<LdapEvent, IngestSummary> LdapIngest =
        Create(LdapEventCollector.Descriptor, LdapEvent.Parser, IngestSummary.Parser);

    public static readonly Method<RpcEvent, IngestSummary> RpcIngest =
        Create(RpcEventCollector.Descriptor, RpcEvent.Parser, IngestSummary.Parser);

    public static readonly Method<ClusterMembersRequest, ClusterMembersReply> ClusterMembers =
        Create(AgentClusterService.Descriptor, ClusterMembersRequest.Parser, ClusterMembersReply.Parser);

    // 서비스마다 메서드가 하나뿐이다(4.2절).
    private static Method<TRequest, TResponse> Create<TRequest, TResponse>(ServiceDescriptor service, MessageParser<TRequest> request, MessageParser<TResponse> response)
        where TRequest : IMessage<TRequest>
        where TResponse : IMessage<TResponse>
    {
        var method = service.Methods.Single();
        var type = method.IsClientStreaming ? MethodType.ClientStreaming : MethodType.Unary;
        return new(type, service.FullName, method.Name, MarshallerOf(request), MarshallerOf(response));
    }

    private static Marshaller<T> MarshallerOf<T>(MessageParser<T> parser)
        where T : IMessage<T> =>
        Marshallers.Create(message => message.ToByteArray(), parser.ParseFrom);
}
