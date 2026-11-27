using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>요청을 만들었거나, CA 파일을 읽지 못해 이 시도를 접어야 하는 원인이다.</summary>
public sealed record PortalRequestBuild(PortalConnectRequest? Request, string? Failure);

/// <summary>시도마다 핸드셰이크 요청을 만든다. 인증 헤더와 CA 파일 읽기는 REST와 같은 <see cref="PortalRestSecurity"/>가 맡는다(PORTAL-001 BR-14).</summary>
public sealed class PortalHandshakeRequests
{
    private readonly PortalOptions _options;
    private readonly PortalRestSecurity _security;

    public PortalHandshakeRequests(PortalOptions options, PortalRestSecurity security)
    {
        _options = options;
        _security = security;
    }

    public PortalRequestBuild Build()
    {
        var security = _security.Read();
        if (security.Failure is not null)
        {
            return new PortalRequestBuild(null, security.Failure);
        }

        var request = new PortalConnectRequest
        {
            Url = _options.Url,
            Authorization = security.Authorization,
            InsecureSkipVerify = security.InsecureSkipVerify,
            PrivateCaCertificate = security.PrivateCa,
        };
        return new PortalRequestBuild(request, null);
    }
}
