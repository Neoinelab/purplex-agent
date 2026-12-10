using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Communication.Portal;

/// <summary>핸드셰이크를 보내고 101을 받은 WebSocket 연결을 돌려준다. 시간 제한은 부르는 쪽 토큰이 정한다(BR-17).</summary>
public sealed class WebSocketPortalConnector : IPortalConnector
{
    private const string AuthorizationHeader = "Authorization";

    public async Task<IPortalConnection> ConnectAsync(PortalConnectRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var privateCa = request.PrivateCaCertificate is { } bytes ? new X509Certificate2(bytes) : null;
        var socket = new ClientWebSocket();
        try
        {
            Configure(socket, request, privateCa);
            await socket.ConnectAsync(new Uri(request.Url, UriKind.Absolute), cancellationToken).ConfigureAwait(false);
            return new WebSocketPortalConnection(socket);
        }
        catch (WebSocketException) when (IsRejected(socket))
        {
            var status = (int)socket.HttpStatusCode;
            socket.Dispose();
            throw new PortalHandshakeRejectedException(status);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static void Configure(ClientWebSocket socket, PortalConnectRequest request, X509Certificate2? privateCa)
    {
        socket.Options.CollectHttpResponseDetails = true;
        if (request.Authorization is { } authorization)
        {
            socket.Options.SetRequestHeader(AuthorizationHeader, authorization);
        }

        if (request.ClientCertificate is { } files)
        {
            socket.Options.ClientCertificates.Add(ReadClientCertificate(files));
        }

        if (PortalCertificateCallback.Create(request, privateCa) is { } callback)
        {
            socket.Options.RemoteCertificateValidationCallback = callback;
        }
    }

    private static X509Certificate2 ReadClientCertificate(PortalClientCertificateFiles files)
    {
        using var pem = X509Certificate2.CreateFromPemFile(files.CertPath, files.KeyPath);
        return new X509Certificate2(pem.Export(X509ContentType.Pkcs12));
    }

    private static bool IsRejected(ClientWebSocket socket) => (int)socket.HttpStatusCode is > 0 and not 101;
}
