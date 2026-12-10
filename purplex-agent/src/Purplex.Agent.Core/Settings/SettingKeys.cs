namespace Purplex.Agent.Core.Settings;

/// <summary>Agent 구역의 설정 키 이름. 평탄화한 구성 이름은 "Agent:" 접두어를 붙인다.</summary>
public static class SettingKeys
{
    public const string Section = "Agent";
    public const string Prefix = "Agent:";

    public const string AgentId = "AgentId";
    public const string ProtectionMode = "ProtectionMode";
    public const string LdapRulesPath = "LdapRulesPath";
    public const string RpcRulesPath = "RpcRulesPath";
    public const string RpcPlatformFiltersPath = "RpcPlatformFiltersPath";
    public const string LdapHookDllPath = "LdapHookDllPath";
    public const string RpcHookDllPath = "RpcHookDllPath";
    public const string LogLevel = "LogLevel";
    public const string LogPath = "LogPath";
    public const string MetricsPort = "MetricsPort";
    public const string PipeEventBufferCapacity = "PipeEventBufferCapacity";
    public const string MaxQueueItems = "MaxQueueItems";
    public const string MaxEventsPerSecond = "MaxEventsPerSecond";
    public const string NativeEventQueueMaxLines = "NativeEventQueueMaxLines";
    public const string RuleCheckIntervalSec = "RuleCheckIntervalSec";
    public const string LdapRuleApplyTimeoutSec = "LdapRuleApplyTimeoutSec";
    public const string SymbolSearchPath = "SymbolSearchPath";
    public const string RpcEventBufferCapacity = "RpcEventBufferCapacity";
    public const string RpcPipeMaxInstances = "RpcPipeMaxInstances";
    public const string RpcNativeEventQueueMaxLines = "RpcNativeEventQueueMaxLines";
    public const string RpcInjectionProbeIntervalSec = "RpcInjectionProbeIntervalSec";
    public const string DllCounterReportIntervalSec = "DllCounterReportIntervalSec";
    public const string ServerPortalUrl = "ServerPortalUrl";
    public const string WebSocketPath = "WebSocketPath";
    public const string PortalTls = "PortalTls";
    public const string PortalInsecureSkipVerify = "PortalInsecureSkipVerify";
    public const string TlsCaCertPath = "TlsCaCertPath";
    public const string TlsCertPath = "TlsCertPath";
    public const string TlsKeyPath = "TlsKeyPath";
    public const string HeartbeatIntervalSec = "HeartbeatIntervalSec";
    public const string ReconnectInitialDelaySec = "ReconnectInitialDelaySec";
    public const string ReconnectMaxDelaySec = "ReconnectMaxDelaySec";
    public const string LogDiskThresholdPercent = "LogDiskThresholdPercent";
    public const string LogRetentionDays = "LogRetentionDays";
    public const string LogCompressAfterDays = "LogCompressAfterDays";
    public const string LdapCollectorUrls = "LdapCollectorUrls";
    public const string RpcCollectorUrls = "RpcCollectorUrls";
    public const string ClusterDiscoveryIntervalSec = "ClusterDiscoveryIntervalSec";
    public const string TopologyRefreshIntervalSec = "TopologyRefreshIntervalSec";
    public const string GrpcOutputMode = "GrpcOutputMode";
    public const string GrpcStreamMaxMessages = "GrpcStreamMaxMessages";
    public const string GrpcStreamMaxAgeMinutes = "GrpcStreamMaxAgeMinutes";
    public const string GrpcTls = "GrpcTls";
    public const string GrpcTlsCertPath = "GrpcTlsCertPath";
    public const string GrpcTlsKeyPath = "GrpcTlsKeyPath";
    public const string GrpcTlsCaCertPath = "GrpcTlsCaCertPath";
    public const string GrpcInsecureSkipVerify = "GrpcInsecureSkipVerify";
    public const string SentEventLogEnabled = "SentEventLogEnabled";
    public const string QueueDirectory = "QueueDirectory";
    public const string RpcQueueDirectory = "RpcQueueDirectory";
    public const string MaxDiskUsagePercent = "MaxDiskUsagePercent";
    public const string FasterLogProducerCapacity = "FasterLogProducerCapacity";
    public const string FasterLogCommitBatchSize = "FasterLogCommitBatchSize";
    public const string FasterLogCommitIntervalMs = "FasterLogCommitIntervalMs";
    public const string FasterLogMaxRecordBytes = "FasterLogMaxRecordBytes";
    public const string FasterLogFailurePendingThreshold = "FasterLogFailurePendingThreshold";
    public const string FasterLogSegmentSizeMB = "FasterLogSegmentSizeMB";
    public const string FasterLogConsumerRetryMs = "FasterLogConsumerRetryMs";
    public const string WriteToEventLog = "WriteToEventLog";
    public const string HealthCheckIntervalSec = "HealthCheckIntervalSec";
    public const string SidRefreshIntervalSec = "SidRefreshIntervalSec";

    /// <summary>값이 목록인 키. 구성 이름은 항목마다 "Agent:LdapCollectorUrls:0"처럼 번호가 붙는다(COLL-001 BR-75).</summary>
    public static IReadOnlyList<string> Lists { get; } = [LdapCollectorUrls, RpcCollectorUrls];

    public static IReadOnlyList<string> All { get; } =
    [
        AgentId,
        ProtectionMode,
        LdapRulesPath,
        RpcRulesPath,
        RpcPlatformFiltersPath,
        LdapHookDllPath,
        RpcHookDllPath,
        LogLevel,
        LogPath,
        MetricsPort,
        PipeEventBufferCapacity,
        MaxQueueItems,
        MaxEventsPerSecond,
        NativeEventQueueMaxLines,
        RuleCheckIntervalSec,
        LdapRuleApplyTimeoutSec,
        SymbolSearchPath,
        RpcEventBufferCapacity,
        RpcPipeMaxInstances,
        RpcNativeEventQueueMaxLines,
        RpcInjectionProbeIntervalSec,
        DllCounterReportIntervalSec,
        ServerPortalUrl,
        WebSocketPath,
        PortalTls,
        PortalInsecureSkipVerify,
        TlsCaCertPath,
        TlsCertPath,
        TlsKeyPath,
        HeartbeatIntervalSec,
        ReconnectInitialDelaySec,
        ReconnectMaxDelaySec,
        LogDiskThresholdPercent,
        LogRetentionDays,
        LogCompressAfterDays,
        ClusterDiscoveryIntervalSec,
        TopologyRefreshIntervalSec,
        GrpcOutputMode,
        GrpcStreamMaxMessages,
        GrpcStreamMaxAgeMinutes,
        GrpcTls,
        GrpcTlsCertPath,
        GrpcTlsKeyPath,
        GrpcTlsCaCertPath,
        GrpcInsecureSkipVerify,
        SentEventLogEnabled,
        QueueDirectory,
        RpcQueueDirectory,
        MaxDiskUsagePercent,
        FasterLogProducerCapacity,
        FasterLogCommitBatchSize,
        FasterLogCommitIntervalMs,
        FasterLogMaxRecordBytes,
        FasterLogFailurePendingThreshold,
        FasterLogSegmentSizeMB,
        FasterLogConsumerRetryMs,
        WriteToEventLog,
        HealthCheckIntervalSec,
        SidRefreshIntervalSec,
    ];
}
