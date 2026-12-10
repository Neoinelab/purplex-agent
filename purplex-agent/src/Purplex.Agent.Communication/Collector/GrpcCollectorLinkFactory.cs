using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Grpc.Core;
using Grpc.Net.Client;

namespace Purplex.Agent.Communication.Collector;

/// <summary>제품 연결: 노드 주소 하나에 GrpcChannel 하나(SocketsHttpHandler, 클라이언트 인증서, <see cref="CollectorTrustCallback"/>).</summary>
public sealed class GrpcCollectorLinkFactory : ICollectorLinkFactory
{
    /// <summary>주소가 URL이 되지 못하면 예외를 던진다. 그때는 만들던 handler와 요청의 인증서를 놓고 던진다(BR-84).</summary>
    public ICollectorLink Create(CollectorLinkRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var handler = new SocketsHttpHandler
        {
            // LDAP·RPC 스트림이 HTTP/2 연결 하나를 나눠 쓴다(BR-43).
            EnableMultipleHttp2Connections = false,
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = CollectorTrustCallback.Create(request.Trust),
            },
        };
        if (request.ClientCertificate is { } certificate)
        {
            handler.SslOptions.ClientCertificates = new X509CertificateCollection { certificate };
            // 서버의 허용 발급자 목록에 없어도 설정한 인증서를 내민다.
            handler.SslOptions.LocalCertificateSelectionCallback = (_, _, _, _, _) => certificate;
        }

        try
        {
            var channel = GrpcChannel.ForAddress(request.Address, new GrpcChannelOptions { HttpHandler = handler, DisposeHttpClient = true });
            return new GrpcCollectorLink(channel, request);
        }
        catch
        {
            handler.Dispose();
            request.ReleaseCredentials();
            throw;
        }
    }

    private sealed class GrpcCollectorLink : ICollectorLink
    {
        private readonly GrpcChannel _channel;
        private readonly CollectorLinkRequest _request;

        // 연결마다 읽은 인증서와 CA는 이 연결이 끝날 때 놓는다.
        public GrpcCollectorLink(GrpcChannel channel, CollectorLinkRequest request)
        {
            _channel = channel;
            _request = request;
            Invoker = channel.CreateCallInvoker();
        }

        public CallInvoker Invoker { get; }

        public Task ConnectAsync(CancellationToken cancellationToken) => _channel.ConnectAsync(cancellationToken);

        public void Dispose()
        {
            _channel.Dispose();
            _request.ReleaseCredentials();
        }
    }
}
