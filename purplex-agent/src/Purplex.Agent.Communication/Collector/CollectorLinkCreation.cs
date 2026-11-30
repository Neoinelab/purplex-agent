namespace Purplex.Agent.Communication.Collector;

/// <summary>연결 만들기의 결과: 만든 연결 또는 실패 원인(C8).</summary>
internal sealed record CollectorLinkCreated(ICollectorLink? Link, string? Failure);

/// <summary>
/// 연결 만들기에서 난 예외를 원인 글자로 바꾼다(COLL-001 BR-84). 노드 ip가 URL이 되지 못하면 GrpcChannel이 예외를 던진다.
/// 전송과 목록 묻기가 같은 규칙을 쓰게 한 곳에 둔다. 실패하면 요청의 인증서를 놓는다.
/// </summary>
internal static class CollectorLinkCreation
{
    public static CollectorLinkCreated Create(ICollectorLinkFactory factory, CollectorLinkRequest request)
    {
        try
        {
            return new CollectorLinkCreated(factory.Create(request), null);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            request.ReleaseCredentials();
            return new CollectorLinkCreated(null, CollectorFailureText.Of(exception));
        }
    }
}
