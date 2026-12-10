namespace Purplex.Agent.Core.Portal;

/// <summary>핸드셰이크 요청. Authorization은 헤더 값 전체(<c>Bearer ...</c>)이고 토큰이 없으면 null이다(BR-9).</summary>
public sealed record PortalConnectRequest
{
    public required string Url { get; init; }

    public string? Authorization { get; init; }

    public bool InsecureSkipVerify { get; init; }

    /// <summary>사설 CA 인증서 바이트(공개 부분). 파일은 시도마다 읽는다(BR-14).</summary>
    public byte[]? PrivateCaCertificate { get; init; }

    public PortalClientCertificateFiles? ClientCertificate { get; init; }
}

/// <summary>WebSocket에 내밀 클라이언트 인증서와 개인키 PEM 파일(PORTAL-001 BR-15).</summary>
public sealed record PortalClientCertificateFiles(string CertPath, string KeyPath);

public enum PortalFragmentKind
{
    Text,
    Binary,
    Close,
}

/// <summary>WebSocket 프레임 하나. Close 프레임이면 CloseCode가 닫는 이유 코드다.</summary>
public sealed record PortalFragment(PortalFragmentKind Kind, byte[] Data, bool EndOfMessage, int CloseCode);

/// <summary>포털이 핸드셰이크에 101이 아닌 HTTP 응답을 보냈다(BR-24).</summary>
public sealed class PortalHandshakeRejectedException : Exception
{
    public PortalHandshakeRejectedException(int statusCode)
        : base($"HTTP {statusCode}")
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}

/// <summary>열린 연결 하나. 보내기는 한 번에 하나씩 부른다(BR-38).</summary>
public interface IPortalConnection : IAsyncDisposable
{
    Task SendTextAsync(string text, CancellationToken cancellationToken);

    Task<PortalFragment> ReceiveAsync(CancellationToken cancellationToken);

    Task CloseAsync(int code, string description, CancellationToken cancellationToken);
}

/// <summary>핸드셰이크까지 끝낸 연결을 돌려주는 포트. 구현은 Communication의 WebSocket 어댑터다.</summary>
public interface IPortalConnector
{
    Task<IPortalConnection> ConnectAsync(PortalConnectRequest request, CancellationToken cancellationToken);
}
