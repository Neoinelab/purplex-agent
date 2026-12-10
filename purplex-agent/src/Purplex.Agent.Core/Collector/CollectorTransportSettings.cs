using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Collector;

/// <summary>Collector mTLS 설정(COLL-001 BR-58~BR-61). 파일은 연결할 때마다 읽으므로 여기에는 경로만 둔다.</summary>
public sealed record CollectorTlsSettings
{
    public bool Enabled { get; init; }

    public string CertPath { get; init; } = string.Empty;

    public string KeyPath { get; init; } = string.Empty;

    public string CaCertPath { get; init; } = string.Empty;

    public bool InsecureSkipVerify { get; init; }

    /// <summary>gRPC 전용 경로가 비면 포털과 함께 쓰는 공용 경로를 쓴다.</summary>
    public static string Pick(string grpcPath, string commonPath) => string.IsNullOrEmpty(grpcPath) ? commonPath : grpcPath;

    public static CollectorTlsSettings From(AgentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new CollectorTlsSettings
        {
            Enabled = settings.GrpcTls,
            CertPath = Pick(settings.GrpcTlsCertPath, settings.TlsCertPath),
            KeyPath = Pick(settings.GrpcTlsKeyPath, settings.TlsKeyPath),
            CaCertPath = Pick(settings.GrpcTlsCaCertPath, settings.TlsCaCertPath),
            InsecureSkipVerify = settings.GrpcInsecureSkipVerify,
        };
    }
}

/// <summary>
/// 전송 창구 설정. 기본값은 4.6절 기본값과 같다. 노드 쉬는 시간은 포털 재연결 키를 함께 쓴다(BR-46, Q13).
/// </summary>
public sealed record CollectorTransportSettings
{
    public CollectorOutputMode OutputMode { get; init; } = CollectorOutputMode.Enriched;

    /// <summary>포털 봉투의 agentIp와 같은 값(BR-29).</summary>
    public string AgentIp { get; init; } = string.Empty;

    public int StreamMaxMessages { get; init; } = AgentSettingDefaults.GrpcStreamMaxMessages;

    public int StreamMaxAgeMinutes { get; init; } = AgentSettingDefaults.GrpcStreamMaxAgeMinutes;

    public int PauseInitialSec { get; init; } = AgentSettingDefaults.ReconnectInitialDelaySec;

    public int PauseMaxSec { get; init; } = AgentSettingDefaults.ReconnectMaxDelaySec;

    public CollectorTlsSettings Tls { get; init; } = new();

    /// <summary>설정에서 만든다. agentIp는 포털 봉투와 같은 원천에서 받는다(같은 계산은 한 곳에).</summary>
    public static CollectorTransportSettings From(AgentSettings settings, string agentIp)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new CollectorTransportSettings
        {
            OutputMode = settings.GrpcOutputMode,
            AgentIp = agentIp,
            StreamMaxMessages = settings.GrpcStreamMaxMessages,
            StreamMaxAgeMinutes = settings.GrpcStreamMaxAgeMinutes,
            PauseInitialSec = settings.ReconnectInitialDelaySec,
            PauseMaxSec = settings.ReconnectMaxDelaySec,
            Tls = CollectorTlsSettings.From(settings),
        };
    }
}
