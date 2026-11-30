namespace Purplex.Agent.Core.Settings;

/// <summary>검증이 끝난 에이전트 설정(Phase 0의 10개 키, LDAP 통로 키 6개, RPC 통로 키 3개). 속성 이름은 설정 키 이름과 같다.</summary>
public sealed record AgentSettings
{
    public required string AgentId { get; init; }

    public required ProtectionMode ProtectionMode { get; init; }

    public required string LdapRulesPath { get; init; }

    public required string RpcRulesPath { get; init; }

    public required string RpcPlatformFiltersPath { get; init; }

    public required string LdapHookDllPath { get; init; }

    public required string RpcHookDllPath { get; init; }

    public required AgentLogLevel LogLevel { get; init; }

    public required string LogPath { get; init; }

    public required int MetricsPort { get; init; }

    public required int PipeEventBufferCapacity { get; init; }

    public required int MaxQueueItems { get; init; }

    public required int MaxEventsPerSecond { get; init; }

    public required int NativeEventQueueMaxLines { get; init; }

    public required int RuleCheckIntervalSec { get; init; }

    public required int LdapRuleApplyTimeoutSec { get; init; }

    public required string SymbolSearchPath { get; init; }

    public required int RpcEventBufferCapacity { get; init; }

    public required int RpcPipeMaxInstances { get; init; }

    public required int RpcNativeEventQueueMaxLines { get; init; }

    /// <summary>주입 조사 주기(초). 0 이하면 조사를 끈다(RPC-002 BR-32).</summary>
    public required int RpcInjectionProbeIntervalSec { get; init; }

    /// <summary>두 DLL이 누적 수를 보고하는 주기(초). 1~3600(LDAP-005).</summary>
    public required int DllCounterReportIntervalSec { get; init; }

    /// <summary>포털 기준 주소(PORTAL-001 BR-1).</summary>
    public required string ServerPortalUrl { get; init; }

    public required string WebSocketPath { get; init; }

    /// <summary>실제 암호화는 주소 방식이 정한다. 어긋나면 경고만 남긴다(BR-12).</summary>
    public required bool PortalTls { get; init; }

    public required bool PortalInsecureSkipVerify { get; init; }

    /// <summary>빈 글자면 사설 CA를 쓰지 않는다.</summary>
    public required string TlsCaCertPath { get; init; }

    public required int HeartbeatIntervalSec { get; init; }

    public required int ReconnectInitialDelaySec { get; init; }

    public required int ReconnectMaxDelaySec { get; init; }

    /// <summary>로그 드라이브 사용률이 이 값 이상이면 DEBUG 전환을 막는다(PORTAL-003 BR-17). 1~100.</summary>
    public required int LogDiskThresholdPercent { get; init; }
}
