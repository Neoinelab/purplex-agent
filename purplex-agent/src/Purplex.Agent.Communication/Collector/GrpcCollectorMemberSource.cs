using Grpc.Core;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Grpc;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// GetClusterMembers 어댑터(COLL-001 BR-37). TLS 규칙은 전송과 같다(BR-63). 시간 제한은 부르는 쪽(Core)이 토큰으로 잰다.
/// 묻기마다 연결을 새로 만들고 닫는다. 목록 묻기는 드물고, 전송 연결의 상태에 묶이지 않게 하려는 것이다.
/// </summary>
public sealed class GrpcCollectorMemberSource : ICollectorMemberSource
{
    private readonly ICollectorLinkFactory _links;
    private readonly CollectorTlsSettings _tls;

    public GrpcCollectorMemberSource(ICollectorLinkFactory links, CollectorTlsSettings tls)
    {
        _links = links;
        _tls = tls;
    }

    public async Task<CollectorMemberAnswer> AskAsync(string address, CancellationToken cancellationToken)
    {
        var preparation = CollectorCredentialFiles.Prepare(address, _tls);
        if (preparation.Request is null)
        {
            return new CollectorMemberAnswer(null, preparation.Failure);
        }

        var created = CollectorLinkCreation.Create(_links, preparation.Request);
        if (created.Link is null)
        {
            return new CollectorMemberAnswer(null, created.Failure);
        }

        using var link = created.Link;
        try
        {
            using var call = link.Invoker.AsyncUnaryCall(CollectorMethods.ClusterMembers, null, new CallOptions(cancellationToken: cancellationToken), new ClusterMembersRequest());
            var reply = await call.ResponseAsync.WaitAsync(cancellationToken).ConfigureAwait(false);
            return new CollectorMemberAnswer([.. reply.Members.Select(member => new ClusterMemberEntry(member.NodeId, member.Ip, member.GrpcPort))], null);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception exception)
        {
            return new CollectorMemberAnswer(null, CollectorFailureText.Of(exception));
        }
    }
}
