using Purplex.Agent.Core.Portal;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>REST 요청에 실을 인증 헤더와 인증서 검증 설정. CA 파일을 읽지 못하면 Failure에 원인이 있다.</summary>
public sealed record RestSecurity(string? Authorization, bool InsecureSkipVerify, byte[]? PrivateCa, string? Failure);

/// <summary>
/// 포털 TLS 규칙(PORTAL-001 BR-9·BR-13·BR-14)을 WebSocket과 REST가 함께 쓰도록 한 곳에서 만든다.
/// CA 파일은 읽을 때마다 읽어 운영자가 고친 파일이 다음 시도에 반영되게 한다.
/// </summary>
public sealed class PortalRestSecurity
{
    private readonly PortalOptions _options;
    private readonly PortalCredential _credential;
    private readonly PortalCaCertificateFile _ca;

    public PortalRestSecurity(PortalOptions options, PortalCredential credential, PortalCaCertificateFile ca)
    {
        _options = options;
        _credential = credential;
        _ca = ca;
    }

    public RestSecurity Read()
    {
        byte[]? caBytes = null;
        if (_options.UsesTls && _ca.IsConfigured)
        {
            try
            {
                caBytes = _ca.Read();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return new RestSecurity(null, false, null, PortalFailureText.CaFileUnreadable(_ca.Path, exception));
            }
        }

        return new RestSecurity(_credential.Authorization, _options.InsecureSkipVerify, caBytes, null);
    }
}
