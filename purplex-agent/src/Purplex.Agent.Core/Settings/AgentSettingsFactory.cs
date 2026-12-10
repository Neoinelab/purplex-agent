namespace Purplex.Agent.Core.Settings;

/// <summary>평탄화한 구성 값(키 "Agent:LogLevel")을 검증해 AgentSettings로 만든다. 키가 없으면 기본값.</summary>
public static class AgentSettingsFactory
{
    // Windows는 255를 "인스턴스 수 제한 없음"이라는 특별한 값으로 쓰므로 254까지만 허용한다.
    private const int MaxPipeInstances = 254;

    // .NET 타이머가 받는 간격에는 상한이 있어 아주 큰 값이면 조사 작업이 예외로 멈춘다. 하루보다 긴 주기는 쓸모도 없다(RPC-002 BR-32).
    private const int MaxProbeIntervalSec = 86400;

    // DLL이 헤더 값 3601 이상을 기본값으로 되돌리므로 에이전트도 같은 상한에서 막는다(LDAP-005 BR-2·BR-11).
    private const int MaxCounterReportIntervalSec = 3600;

    private const int MinSidRefreshSec = 60;
    private const int MaxSidRefreshSec = 3600;

    public static AgentSettingsResult Create(IReadOnlyDictionary<string, string?> values, SettingsContext context)
    {
        var defaults = AgentSettingDefaults.For(context);
        var reader = new SettingValueReader(values);

        var interval = reader.IntAtLeast(SettingKeys.RuleCheckIntervalSec, defaults.RuleCheckIntervalSec, 1);
        var reconnectInitial = reader.IntInRange(SettingKeys.ReconnectInitialDelaySec, defaults.ReconnectInitialDelaySec, PortalSettingRanges.Seconds);
        var grpcTls = reader.Boolean(SettingKeys.GrpcTls, defaults.GrpcTls);
        var queueDirectory = reader.QueueFolder(SettingKeys.QueueDirectory, defaults.QueueDirectory);

        var settings = new AgentSettings
        {
            AgentId = reader.AgentId(defaults.AgentId),
            ProtectionMode = reader.Enumeration(SettingKeys.ProtectionMode, defaults.ProtectionMode),
            LdapRulesPath = reader.FullPath(SettingKeys.LdapRulesPath, defaults.LdapRulesPath),
            RpcRulesPath = reader.FullPath(SettingKeys.RpcRulesPath, defaults.RpcRulesPath),
            RpcPlatformFiltersPath = reader.FullPath(SettingKeys.RpcPlatformFiltersPath, defaults.RpcPlatformFiltersPath),
            LdapHookDllPath = reader.FullPath(SettingKeys.LdapHookDllPath, defaults.LdapHookDllPath),
            RpcHookDllPath = reader.FullPath(SettingKeys.RpcHookDllPath, defaults.RpcHookDllPath),
            LogLevel = reader.Enumeration(SettingKeys.LogLevel, defaults.LogLevel),
            LogPath = reader.FullPath(SettingKeys.LogPath, defaults.LogPath),
            MetricsPort = reader.Port(SettingKeys.MetricsPort, defaults.MetricsPort),
            PipeEventBufferCapacity = reader.IntAtLeast(SettingKeys.PipeEventBufferCapacity, defaults.PipeEventBufferCapacity, 1),
            MaxQueueItems = reader.IntAtLeast(SettingKeys.MaxQueueItems, defaults.MaxQueueItems, 1),
            MaxEventsPerSecond = reader.IntAtLeast(SettingKeys.MaxEventsPerSecond, defaults.MaxEventsPerSecond, 0),
            NativeEventQueueMaxLines = reader.IntAtLeast(SettingKeys.NativeEventQueueMaxLines, defaults.NativeEventQueueMaxLines, 1),
            RuleCheckIntervalSec = interval,
            LdapRuleApplyTimeoutSec = reader.IntGreaterThan(SettingKeys.LdapRuleApplyTimeoutSec, defaults.LdapRuleApplyTimeoutSec, interval),
            SymbolSearchPath = reader.NonBlank(SettingKeys.SymbolSearchPath, defaults.SymbolSearchPath, "비어 있지 않은 심볼 경로"),
            RpcEventBufferCapacity = reader.IntAtLeast(SettingKeys.RpcEventBufferCapacity, defaults.RpcEventBufferCapacity, 1),
            RpcPipeMaxInstances = reader.IntInRange(SettingKeys.RpcPipeMaxInstances, defaults.RpcPipeMaxInstances, new IntRange(1, MaxPipeInstances)),
            RpcNativeEventQueueMaxLines = reader.IntAtLeast(SettingKeys.RpcNativeEventQueueMaxLines, defaults.RpcNativeEventQueueMaxLines, 1),
            RpcInjectionProbeIntervalSec = reader.SignedIntAtMost(SettingKeys.RpcInjectionProbeIntervalSec, defaults.RpcInjectionProbeIntervalSec, MaxProbeIntervalSec),
            DllCounterReportIntervalSec = reader.IntInRange(SettingKeys.DllCounterReportIntervalSec, defaults.DllCounterReportIntervalSec, new IntRange(1, MaxCounterReportIntervalSec)),
            ServerPortalUrl = reader.PortalUrl(defaults.ServerPortalUrl),
            WebSocketPath = reader.PortalPath(defaults.WebSocketPath),
            PortalTls = reader.Boolean(SettingKeys.PortalTls, defaults.PortalTls),
            PortalInsecureSkipVerify = reader.Boolean(SettingKeys.PortalInsecureSkipVerify, defaults.PortalInsecureSkipVerify),
            TlsCaCertPath = reader.OptionalFullPath(SettingKeys.TlsCaCertPath, defaults.TlsCaCertPath),
            TlsCertPath = reader.OptionalFullPath(SettingKeys.TlsCertPath, defaults.TlsCertPath),
            TlsKeyPath = reader.OptionalFullPath(SettingKeys.TlsKeyPath, defaults.TlsKeyPath),
            HeartbeatIntervalSec = reader.IntInRange(SettingKeys.HeartbeatIntervalSec, defaults.HeartbeatIntervalSec, PortalSettingRanges.Seconds),
            ReconnectInitialDelaySec = reconnectInitial,
            ReconnectMaxDelaySec = reader.ReconnectMax(defaults.ReconnectMaxDelaySec, reconnectInitial),
            LogDiskThresholdPercent = reader.IntInRange(SettingKeys.LogDiskThresholdPercent, defaults.LogDiskThresholdPercent, PortalSettingRanges.Percent),
            LogRetentionDays = reader.IntInRange(SettingKeys.LogRetentionDays, defaults.LogRetentionDays, RetentionSettingRanges.Days),
            LogCompressAfterDays = reader.IntInRange(SettingKeys.LogCompressAfterDays, defaults.LogCompressAfterDays, RetentionSettingRanges.Days),
            LdapCollectorUrls = reader.FallbackUrls(SettingKeys.LdapCollectorUrls, grpcTls),
            RpcCollectorUrls = reader.FallbackUrls(SettingKeys.RpcCollectorUrls, grpcTls),
            ClusterDiscoveryIntervalSec = reader.IntUpTo(SettingKeys.ClusterDiscoveryIntervalSec, defaults.ClusterDiscoveryIntervalSec, CollectorSettingRanges.MaxDiscoverySeconds),
            TopologyRefreshIntervalSec = reader.WholeNumberInRange(SettingKeys.TopologyRefreshIntervalSec, defaults.TopologyRefreshIntervalSec, CollectorSettingRanges.TopologySeconds),
            GrpcOutputMode = reader.OutputMode(defaults.GrpcOutputMode),
            GrpcStreamMaxMessages = reader.WholeNumberInRange(SettingKeys.GrpcStreamMaxMessages, defaults.GrpcStreamMaxMessages, CollectorSettingRanges.StreamMessages),
            GrpcStreamMaxAgeMinutes = reader.WholeNumberInRange(SettingKeys.GrpcStreamMaxAgeMinutes, defaults.GrpcStreamMaxAgeMinutes, CollectorSettingRanges.StreamMinutes),
            GrpcTls = grpcTls,
            GrpcTlsCertPath = reader.OptionalFullPath(SettingKeys.GrpcTlsCertPath, defaults.GrpcTlsCertPath),
            GrpcTlsKeyPath = reader.OptionalFullPath(SettingKeys.GrpcTlsKeyPath, defaults.GrpcTlsKeyPath),
            GrpcTlsCaCertPath = reader.OptionalFullPath(SettingKeys.GrpcTlsCaCertPath, defaults.GrpcTlsCaCertPath),
            GrpcInsecureSkipVerify = reader.Boolean(SettingKeys.GrpcInsecureSkipVerify, defaults.GrpcInsecureSkipVerify),
            SentEventLogEnabled = reader.Boolean(SettingKeys.SentEventLogEnabled, defaults.SentEventLogEnabled),
            QueueDirectory = queueDirectory,
            RpcQueueDirectory = reader.SecondQueueFolder(defaults.RpcQueueDirectory, queueDirectory),
            MaxDiskUsagePercent = reader.WholeNumberInRange(SettingKeys.MaxDiskUsagePercent, defaults.MaxDiskUsagePercent, WalSettingRanges.Percent),
            FasterLogProducerCapacity = reader.WholeNumberInRange(SettingKeys.FasterLogProducerCapacity, defaults.FasterLogProducerCapacity, WalSettingRanges.ProducerCapacity),
            FasterLogCommitBatchSize = reader.WholeNumberInRange(SettingKeys.FasterLogCommitBatchSize, defaults.FasterLogCommitBatchSize, WalSettingRanges.CommitBatchSize),
            FasterLogCommitIntervalMs = reader.WholeNumberInRange(SettingKeys.FasterLogCommitIntervalMs, defaults.FasterLogCommitIntervalMs, WalSettingRanges.CommitIntervalMs),
            FasterLogMaxRecordBytes = reader.WholeNumberInRange(SettingKeys.FasterLogMaxRecordBytes, defaults.FasterLogMaxRecordBytes, WalSettingRanges.MaxRecordBytes),
            FasterLogFailurePendingThreshold = reader.WholeNumberInRange(SettingKeys.FasterLogFailurePendingThreshold, defaults.FasterLogFailurePendingThreshold, WalSettingRanges.PendingThreshold),
            FasterLogSegmentSizeMB = reader.WholeNumberInRange(SettingKeys.FasterLogSegmentSizeMB, defaults.FasterLogSegmentSizeMB, WalSettingRanges.SegmentSizeMB),
            FasterLogConsumerRetryMs = reader.WholeNumberInRange(SettingKeys.FasterLogConsumerRetryMs, defaults.FasterLogConsumerRetryMs, WalSettingRanges.ConsumerRetryMs),
            WriteToEventLog = reader.Boolean(SettingKeys.WriteToEventLog, defaults.WriteToEventLog),
            HealthCheckIntervalSec = reader.IntInRange(SettingKeys.HealthCheckIntervalSec, defaults.HealthCheckIntervalSec, PortalSettingRanges.Seconds),
            SidRefreshIntervalSec = reader.IntInRange(SettingKeys.SidRefreshIntervalSec, defaults.SidRefreshIntervalSec, new IntRange(MinSidRefreshSec, MaxSidRefreshSec)),
        };

        var unknownKeys = UnknownKeyFinder.Find(values);
        return new AgentSettingsResult(reader.Errors.Count == 0 ? settings : null, reader.Errors, unknownKeys);
    }

    /// <summary>다른 키가 잘못돼도 오류를 로그 파일에 남기려고 LogPath만 따로 확인한다. LogPath가 잘못됐으면 null.</summary>
    public static string? ResolveLogPath(IReadOnlyDictionary<string, string?> values, SettingsContext context)
    {
        var reader = new SettingValueReader(values);
        var logPath = reader.FullPath(SettingKeys.LogPath, AgentSettingDefaults.For(context).LogPath);
        return reader.Errors.Count == 0 ? logPath : null;
    }
}
