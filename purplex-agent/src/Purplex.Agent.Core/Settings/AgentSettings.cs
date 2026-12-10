namespace Purplex.Agent.Core.Settings;

/// <summary>검증이 끝난 에이전트 설정(Phase 0의 10개 키, LDAP 통로 키 6개, RPC 통로 키 3개, 포털 키, Collector 키 11개). 속성 이름은 설정 키 이름과 같다.</summary>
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

    public required string TlsCertPath { get; init; }

    public required string TlsKeyPath { get; init; }

    public required int HeartbeatIntervalSec { get; init; }

    public required int ReconnectInitialDelaySec { get; init; }

    public required int ReconnectMaxDelaySec { get; init; }

    /// <summary>로그 드라이브 사용률이 이 값 이상이면 DEBUG 전환을 막는다(PORTAL-003 BR-17). 1~100.</summary>
    public required int LogDiskThresholdPercent { get; init; }

    /// <summary>나이가 이 값보다 큰 정리 대상 로그 파일을 지운다(LOG-001 BR-11). 1~3650.</summary>
    public required int LogRetentionDays { get; init; }

    /// <summary>나이가 이 값보다 크고 지울 나이가 아닌 로그 파일을 압축한다(LOG-001 BR-11). 1~3650.</summary>
    public required int LogCompressAfterDays { get; init; }

    /// <summary>LDAP 비상 주소. 찾은 목록이 비어 있을 때만 쓴다(COLL-001 BR-33).</summary>
    public required IReadOnlyList<string> LdapCollectorUrls { get; init; }

    public required IReadOnlyList<string> RpcCollectorUrls { get; init; }

    /// <summary>읽은 값 그대로다. 다시 묻는 주기는 CollectorRefreshPeriod가 정한다(0 이하는 끔, 1~4는 5초).</summary>
    public required int ClusterDiscoveryIntervalSec { get; init; }

    public required int TopologyRefreshIntervalSec { get; init; }

    public required CollectorOutputMode GrpcOutputMode { get; init; }

    public required int GrpcStreamMaxMessages { get; init; }

    public required int GrpcStreamMaxAgeMinutes { get; init; }

    public required bool GrpcTls { get; init; }

    /// <summary>빈 글자면 설정되지 않은 것이다. 연결할 때 C1·C2로 실패한다(BR-59).</summary>
    public required string GrpcTlsCertPath { get; init; }

    public required string GrpcTlsKeyPath { get; init; }

    public required string GrpcTlsCaCertPath { get; init; }

    public required bool GrpcInsecureSkipVerify { get; init; }

    public required bool SentEventLogEnabled { get; init; }

    /// <summary>LDAP WAL 폴더(PIPE-001 BR-10).</summary>
    public required string QueueDirectory { get; init; }

    /// <summary>RPC WAL 폴더. QueueDirectory와 다른 폴더다(BR-72).</summary>
    public required string RpcQueueDirectory { get; init; }

    /// <summary>WAL 쓰기를 막는 드라이브 사용률(BR-41).</summary>
    public required int MaxDiskUsagePercent { get; init; }

    public required int FasterLogProducerCapacity { get; init; }

    public required int FasterLogCommitBatchSize { get; init; }

    public required int FasterLogCommitIntervalMs { get; init; }

    public required int FasterLogMaxRecordBytes { get; init; }

    public required int FasterLogFailurePendingThreshold { get; init; }

    public required int FasterLogSegmentSizeMB { get; init; }

    public required int FasterLogConsumerRetryMs { get; init; }

    /// <summary>Windows 이벤트 로그 쓰기(BR-57).</summary>
    public required bool WriteToEventLog { get; init; }

    /// <summary>상태 판정 주기(초). 1~3600이고 서비스 시작 때 한 번 읽는다(HEALTH-001 BR-4).</summary>
    public int HealthCheckIntervalSec { get; init; } = 30;

    /// <summary>그룹 SID를 다시 조회하는 주기(초). 60~3600(AGT-002).</summary>
    public int SidRefreshIntervalSec { get; init; } = 600;
}
