using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Portal;

/// <summary>설정에서 한 번 계산한 포털 연결 값. 주소 방식이 암호화 여부를 정하고, 검증을 끄는 설정은 wss일 때만 뜻이 있다(BR-12·BR-15).</summary>
public sealed record PortalOptions
{
    public required string AgentId { get; init; }

    public required string Url { get; init; }

    /// <summary>REST 호출의 기준 주소. ServerPortalUrl에서 끝의 /를 지운 글자다(PORTAL-001 BR-16).</summary>
    public required string BaseUrl { get; init; }

    public required bool UsesTls { get; init; }

    /// <summary>설정 PortalTls의 값. 주소 방식과 다르면 시작 때 경고만 하고 주소를 따른다.</summary>
    public required bool TlsSetting { get; init; }

    public required bool InsecureSkipVerify { get; init; }

    public PortalClientCertificateFiles? ClientCertificate { get; init; }

    public required TimeSpan HeartbeatInterval { get; init; }

    public string Host => PortalAddress.Host(Url);

    public static PortalOptions From(AgentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var usesTls = PortalAddress.UsesTls(settings.ServerPortalUrl);
        return new PortalOptions
        {
            AgentId = settings.AgentId,
            Url = PortalAddress.WebSocketUrl(settings.ServerPortalUrl, settings.WebSocketPath),
            BaseUrl = settings.ServerPortalUrl.TrimEnd('/'),
            UsesTls = usesTls,
            TlsSetting = settings.PortalTls,
            InsecureSkipVerify = usesTls && settings.PortalInsecureSkipVerify,
            ClientCertificate = settings.TlsCertPath.Length > 0 && settings.TlsKeyPath.Length > 0
                ? new PortalClientCertificateFiles(settings.TlsCertPath, settings.TlsKeyPath)
                : null,
            HeartbeatInterval = TimeSpan.FromSeconds(settings.HeartbeatIntervalSec),
        };
    }
}
