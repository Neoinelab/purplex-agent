using System.Security.Cryptography.X509Certificates;
using Grpc.Core;

namespace Purplex.Agent.Communication.Collector;

/// <summary>서버 인증서 검증 설정(COLL-001 BR-60). PrivateCa는 GrpcTlsCaCertPath에서 연결마다 읽은 CA다.</summary>
public sealed record CollectorServerTrust(bool InsecureSkipVerify, X509Certificate2? PrivateCa);

/// <summary>노드 주소 하나로 가는 HTTP/2 연결을 만드는 요청. TLS면 ClientCertificate는 연결마다 파일에서 읽은 인증서(개인키 포함)다.</summary>
public sealed record CollectorLinkRequest(string Address, X509Certificate2? ClientCertificate, CollectorServerTrust Trust)
{
    /// <summary>연결마다 읽은 인증서와 CA를 놓는다. 연결이 끝날 때와 연결을 만들다 실패했을 때 부른다. 두 번 불러도 된다.</summary>
    public void ReleaseCredentials()
    {
        ClientCertificate?.Dispose();
        Trust.PrivateCa?.Dispose();
    }
}

/// <summary>
/// 노드 하나로 가는 연결(gRPC 채널). 같은 노드의 LDAP·RPC 스트림이 같은 Invoker를 쓴다(BR-43).
/// 시간 제한은 부르는 쪽이 토큰과 시계로 잰다.
/// </summary>
public interface ICollectorLink : IDisposable
{
    CallInvoker Invoker { get; }

    Task ConnectAsync(CancellationToken cancellationToken);
}

/// <summary>
/// 연결을 만드는 자리. 시험은 메모리 gRPC 호출 가짜로 바꾼다(BR-79). 제품 구현은 <see cref="GrpcCollectorLinkFactory"/>.
/// 주소가 URL이 되지 못하면 예외를 던질 수 있다. 부르는 쪽이 그 예외를 원인 C8로 바꾼다(BR-84).
/// </summary>
public interface ICollectorLinkFactory
{
    ICollectorLink Create(CollectorLinkRequest request);
}
