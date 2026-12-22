using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Health;

/// <summary>상태 정보에 들어가는 고정 값(서비스가 시작할 때 정해진다).</summary>
public sealed record HealthIdentity(string AgentId, int IntervalSec, DateTimeOffset StartedAt, ProtectionMode Mode);

/// <summary>상태 정보의 값을 읽어 오는 원천들. 모두 이미 있는 객체이거나 읽기 포트다.</summary>
public sealed record HealthComposerSources
{
    public required IPortalCountReader Counts { get; init; }

    public required RuntimeCounters Runtime { get; init; }

    /// <summary>RPC 채널의 처리 수. 있으면 <see cref="Runtime"/>(LDAP)과 합쳐 센다(BR-18). RPC 보호가 꺼져 있으면 null.</summary>
    public RuntimeCounters? RpcRuntime { get; init; }

    public required PublishedRuleLedger Rules { get; init; }

    public required IHealthQueueReader Queues { get; init; }

    public required PortalUsageSampler Usage { get; init; }

    public required LdapInjectionState Injection { get; init; }

    public required IPortalLinkState Portal { get; init; }

    public required InjectionProbeCache Probes { get; init; }

    public required ILogLevelControl LogLevel { get; init; }

    public required StatusReasons Reasons { get; init; }
}

/// <summary>판정 순간의 원천 값으로 상태 정보를 만든다(3.5절). 포털 heartbeat와 같은 원천을 다시 쓴다(BR-16).</summary>
public sealed class AgentHealthComposer : IAgentHealthComposer
{
    private readonly HealthIdentity _identity;
    private readonly HealthComposerSources _sources;

    public AgentHealthComposer(HealthIdentity identity, HealthComposerSources sources)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(sources);
        _identity = identity;
        _sources = sources;
    }

    private bool LdapOn => _identity.Mode != ProtectionMode.Rpc;

    private bool RpcOn => _identity.Mode != ProtectionMode.Ldap;

    public AgentHealth Compose(DateTimeOffset timestamp, IReadOnlyList<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        var line = HealthStatusLine.From(reasons);
        var ldapQueue = _sources.Queues.Read(EventOrigin.Ldap);
        var rpcQueue = _sources.Queues.Read(EventOrigin.Rpc);
        var queues = new HealthQueueFigures(ldapQueue, rpcQueue);
        var runtime = new CombinedRuntimeCounters(_sources.Runtime, _sources.RpcRuntime);
        var rules = new HealthRuleFigures(_sources.Rules, _identity.Mode);
        var usage = _sources.Usage.Sample();
        var counts = _sources.Counts.Read();
        return new AgentHealth
        {
            AgentId = _identity.AgentId,
            Timestamp = timestamp,
            IntervalSec = _identity.IntervalSec,
            Status = line.Status,
            Message = line.Message,
            Reasons = reasons,
            StartedAt = _identity.StartedAt,
            UptimeSec = Math.Max(0, (long)Math.Floor((timestamp - _identity.StartedAt).TotalSeconds)),
            PendingQueueCount = queues.Pending,
            QueueSizeMb = queues.SizeMb,
            EventsPerSecond = counts.EventsPerSecond,
            EventsPerMinute = counts.EventsPerMinute,
            EventsPerHour = counts.EventsPerHour,
            AcceptedPerDay = counts.AcceptedPerDay,
            FailedCount = counts.FailedCountHour,
            TotalProcessed = runtime.Processed,
            AllowedCount = runtime.Allowed,
            BlockedCount = runtime.Blocked,
            LastEventAt = runtime.LastProcessedAt,
            LdapRuleCount = rules.LdapCount,
            LdapRuleVersion = rules.LdapVersion,
            RpcRuleCount = rules.RpcCount,
            RpcRuleVersion = rules.RpcVersion,
            LastRuleDeployedAt = rules.LastWrittenAt,
            CpuUsage = usage.Cpu,
            MemoryUsage = usage.Memory,
            DiskUsage = usage.Disk,
            DebugMode = _sources.LogLevel.Current == AgentLogLevel.Debug,
            DllInjected = LdapOn && _sources.Injection.Injected,
            GrpcConnected = CollectorsConnected(),
            PortalConnected = _sources.Portal.Connected,
            RpcInjectedCount = RpcOn ? _sources.Probes.InjectedCount ?? 0 : 0,
            RpcMissingCount = RpcOn ? _sources.Probes.MissingCount ?? 0 : 0,
            LogLevel = _sources.LogLevel.Current,
            Metrics = queues.Metrics,
        };
    }

    // 켜진 보호의 Collector 사유가 모두 꺼져 있어야 연결된 것이다. 켜진 보호가 없으면 연결된 것이 아니다(BR-20).
    private bool CollectorsConnected()
    {
        var reasons = _sources.Reasons;
        var ldapOk = !LdapOn || reasons.Get(StatusReasonSlot.LdapCollector) is null;
        var rpcOk = !RpcOn || reasons.Get(StatusReasonSlot.RpcCollector) is null;
        return (LdapOn || RpcOn) && ldapOk && rpcOk;
    }
}
