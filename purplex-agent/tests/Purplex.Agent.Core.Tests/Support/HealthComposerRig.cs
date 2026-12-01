using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Fakes.Portal;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 상태 정보 만들기(HEALTH-001 3.5절)를 실제 원천 객체와 대역 위에서 부르는 시험 도구.
/// 계약(Core.Health): <c>new AgentHealthComposer(HealthIdentity, HealthComposerSources).Compose(DateTimeOffset timestamp, IReadOnlyList&lt;string&gt; reasons)</c>.
/// 원천 중 숫자 읽기(<c>IPortalCountReader</c>, <c>IHealthQueueReader</c>)와 포털 연결(<c>IPortalLinkState</c>)만 대역이고, 나머지는 제품 객체다.
/// </summary>
public sealed class HealthComposerRig
{
    public HealthComposerRig()
    {
        Clock.SetUtcNow(HealthSamples.ExampleTimestamp);
        Reasons = new StatusReasons(Log);
        Usage = new PortalUsageSampler(Meter, Clock, Log);
        Queues.Channels[EventOrigin.Ldap] = new ChannelQueueReading(0, 0, 0, 0, null);
        Queues.Channels[EventOrigin.Rpc] = new ChannelQueueReading(0, 0, 0, 0, null);
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public StatusReasons Reasons { get; }

    public FakePortalCounts Counts { get; } = new();

    public RuntimeCounters Runtime { get; } = new();

    public PublishedRuleLedger Rules { get; } = new();

    public FakeHealthQueues Queues { get; } = new();

    public FakeResourceMeter Meter { get; } = new();

    public PortalUsageSampler Usage { get; }

    public LdapInjectionState Injection { get; } = new();

    public FakePortalLink Portal { get; } = new();

    public InjectionProbeCache Probes { get; } = new();

    public FakeLogLevelControl LogLevel { get; } = new(AgentLogLevel.Information);

    public HealthComposerSources Sources => new()
    {
        Counts = Counts,
        Runtime = Runtime,
        Rules = Rules,
        Queues = Queues,
        Usage = Usage,
        Injection = Injection,
        Portal = Portal,
        Probes = Probes,
        LogLevel = LogLevel,
        Reasons = Reasons,
    };

    public AgentHealthComposer Composer(ProtectionMode mode = ProtectionMode.Both) =>
        new(new HealthIdentity("DC01", 30, HealthSamples.StartedAt, mode), Sources);

    /// <summary>지금 시각과 지금 사유로 상태 정보를 하나 만든다.</summary>
    public AgentHealth Compose(ProtectionMode mode = ProtectionMode.Both) =>
        Composer(mode).Compose(Clock.GetUtcNow(), Reasons.Current);
}
