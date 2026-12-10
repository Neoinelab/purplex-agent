namespace Purplex.Agent.Core.Settings;

/// <summary>설정 키 기본값의 기준. 배포 파일에는 값을 두지 않으므로 기본값은 여기 한 곳에서만 정한다.</summary>
public static class AgentSettingDefaults
{
    /// <summary>MetricsPort 기본값. Production 프로필은 배포 프로필 파일이 0으로 덮는다.</summary>
    public const int MetricsPort = 9101;
    public const int PipeEventBufferCapacity = 8192;
    public const int MaxQueueItems = 100000;
    public const int MaxEventsPerSecond = 0;
    public const int NativeEventQueueMaxLines = 65536;
    public const int RuleCheckIntervalSec = 1;
    public const int LdapRuleApplyTimeoutSec = 10;
    public const int RpcEventBufferCapacity = 10000;
    public const int RpcPipeMaxInstances = 32;
    public const int RpcNativeEventQueueMaxLines = 8192;
    public const int RpcInjectionProbeIntervalSec = 60;
    public const int DllCounterReportIntervalSec = 30;
    public const string ServerPortalUrl = "https://mgmt-server:443";
    public const string WebSocketPath = "/ws/agent";
    public const int HeartbeatIntervalSec = 30;
    public const int ReconnectInitialDelaySec = 1;
    public const int ReconnectMaxDelaySec = 60;
    public const int LogDiskThresholdPercent = 95;
    public const int LogRetentionDays = 30;
    public const int LogCompressAfterDays = 7;
    public const int ClusterDiscoveryIntervalSec = 10;
    public const int TopologyRefreshIntervalSec = 60;
    public const int GrpcStreamMaxMessages = 10000;
    public const int GrpcStreamMaxAgeMinutes = 60;
    public const int MaxDiskUsagePercent = 95;
    public const int FasterLogProducerCapacity = 32768;
    public const int FasterLogCommitBatchSize = 256;
    public const int FasterLogCommitIntervalMs = 20;
    public const int FasterLogMaxRecordBytes = 500;
    public const int FasterLogFailurePendingThreshold = 10000;
    public const int FasterLogSegmentSizeMB = 1024;
    public const int FasterLogConsumerRetryMs = 1000;
    public const string SymbolSearchPath = @"srv*C:\Symbols*https://msdl.microsoft.com/download/symbols";

    public static AgentSettings For(SettingsContext context) => new()
    {
        AgentId = context.MachineName,
        ProtectionMode = ProtectionMode.Both,
        LdapRulesPath = Path.Combine(context.ProgramDataDirectory, "rules", "ldap-rules.json"),
        RpcRulesPath = Path.Combine(context.ProgramDataDirectory, "rules", "rpc-rules.json"),
        RpcPlatformFiltersPath = Path.Combine(context.ProgramDataDirectory, "rules", "rpc-platform-filters.json"),
        LdapHookDllPath = Path.Combine(context.ProgramFilesDirectory, "purplex-ldap.dll"),
        RpcHookDllPath = Path.Combine(context.ProgramFilesDirectory, "purplex-rpc.dll"),
        LogLevel = AgentLogLevel.Information,
        LogPath = Path.Combine(context.ProgramDataDirectory, "logs", "agent-.log"),
        MetricsPort = MetricsPort,
        PipeEventBufferCapacity = PipeEventBufferCapacity,
        MaxQueueItems = MaxQueueItems,
        MaxEventsPerSecond = MaxEventsPerSecond,
        NativeEventQueueMaxLines = NativeEventQueueMaxLines,
        RuleCheckIntervalSec = RuleCheckIntervalSec,
        LdapRuleApplyTimeoutSec = LdapRuleApplyTimeoutSec,
        SymbolSearchPath = SymbolSearchPath,
        RpcEventBufferCapacity = RpcEventBufferCapacity,
        RpcPipeMaxInstances = RpcPipeMaxInstances,
        RpcNativeEventQueueMaxLines = RpcNativeEventQueueMaxLines,
        RpcInjectionProbeIntervalSec = RpcInjectionProbeIntervalSec,
        DllCounterReportIntervalSec = DllCounterReportIntervalSec,
        ServerPortalUrl = ServerPortalUrl,
        WebSocketPath = WebSocketPath,
        PortalTls = true,
        PortalInsecureSkipVerify = true,
        TlsCaCertPath = string.Empty,
        TlsCertPath = string.Empty,
        TlsKeyPath = string.Empty,
        HeartbeatIntervalSec = HeartbeatIntervalSec,
        ReconnectInitialDelaySec = ReconnectInitialDelaySec,
        ReconnectMaxDelaySec = ReconnectMaxDelaySec,
        LogDiskThresholdPercent = LogDiskThresholdPercent,
        LogRetentionDays = LogRetentionDays,
        LogCompressAfterDays = LogCompressAfterDays,
        LdapCollectorUrls = [],
        RpcCollectorUrls = [],
        ClusterDiscoveryIntervalSec = ClusterDiscoveryIntervalSec,
        TopologyRefreshIntervalSec = TopologyRefreshIntervalSec,
        GrpcOutputMode = CollectorOutputMode.Enriched,
        GrpcStreamMaxMessages = GrpcStreamMaxMessages,
        GrpcStreamMaxAgeMinutes = GrpcStreamMaxAgeMinutes,
        GrpcTls = false,
        GrpcTlsCertPath = string.Empty,
        GrpcTlsKeyPath = string.Empty,
        GrpcTlsCaCertPath = string.Empty,
        GrpcInsecureSkipVerify = false,
        SentEventLogEnabled = false,
        QueueDirectory = Path.Combine(context.ProgramDataDirectory, "ldap-queue"),
        RpcQueueDirectory = Path.Combine(context.ProgramDataDirectory, "rpc-queue"),
        MaxDiskUsagePercent = MaxDiskUsagePercent,
        FasterLogProducerCapacity = FasterLogProducerCapacity,
        FasterLogCommitBatchSize = FasterLogCommitBatchSize,
        FasterLogCommitIntervalMs = FasterLogCommitIntervalMs,
        FasterLogMaxRecordBytes = FasterLogMaxRecordBytes,
        FasterLogFailurePendingThreshold = FasterLogFailurePendingThreshold,
        FasterLogSegmentSizeMB = FasterLogSegmentSizeMB,
        FasterLogConsumerRetryMs = FasterLogConsumerRetryMs,
        WriteToEventLog = false,
    };
}
