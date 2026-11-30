using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Communication.Tests.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Service.Collector;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>Collector 시험이 정하는 환경(COLL-001).</summary>
public sealed record CollectorRigOptions
{
    /// <summary>Agent 구역 설정(키 이름만).</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    public bool IsService { get; init; } = true;

    public string Mode { get; init; } = "Both";
}

/// <summary>
/// 포털 시험 도구(<see cref="PortalRig"/>) 위에 메모리 gRPC 호출 가짜(<see cref="MemoryCollectorLinks"/>)를 얹은 COLL-001 시험 도구.
/// 기대하는 조립: 서비스 모드이면 컨테이너의 <see cref="IEventTransport"/>가 Collector 전송 창구이고, 그 창구와 GetClusterMembers 묻기가
/// 컨테이너의 <see cref="ICollectorLinkFactory"/>를 쓴다. 이 도구는 시험 도구가 넣는 가짜 전송 창구 등록을 빼서 제품 등록이 쓰이게 한다.
/// 포털 REST 묻기는 <see cref="MemoryCollectorPortal"/>에 진행 중인 요청 수를 세는 감시를 씌운다.
/// </summary>
public sealed class CollectorRig : IDisposable
{
    private CancellationTokenSource? _consumerStop;
    private Task? _consumer;

    public CollectorRig(CollectorRigOptions? options = null)
    {
        options ??= new CollectorRigOptions();
        Rig = new PortalRig(new PortalRigOptions
        {
            Settings = options.Settings,
            IsService = options.IsService,
            Mode = options.Mode,
            Customize = Register,
        });
        Links = new MemoryCollectorLinks(Rig.Clock);
        PortalWatch = new WatchedCollectorPortal(Rig.Collectors);
    }

    public PortalRig Rig { get; }

    public MemoryCollectorLinks Links { get; }

    public WatchedCollectorPortal PortalWatch { get; }

    /// <summary>제품이 정한 목록 묻기 주기는 그대로 두고 그 대기의 시계만 감싼 것. 서비스 모드가 아니면 쓰이지 않는다.</summary>
    public WatchedDiscoveryClock? DiscoveryClock { get; private set; }

    public PortalLog Log => Rig.Log;

    public const string A = "http://10.0.80.11:3030";
    public const string B = "http://10.0.80.12:3030";

    /// <summary>LDAP 전송 대상 반영 로그(L401)가 그 주소들로 남을 때까지 기다린다.</summary>
    public bool WaitForLdapTargets(params string[] addresses) => PortalRig.WaitUntil(() =>
        Log.Infos.Contains($"Collector 전송 대상을 바꿨습니다: LDAP gRPC {addresses.Length}개 ({string.Join(", ", addresses)})"));

    /// <summary>실제 consumer를 배경에서 돌린다(서비스의 공유 consumer 대신).</summary>
    public void StartConsumer()
    {
        _consumerStop = new CancellationTokenSource();
        _consumer = Rig.Get<EventConsumer>().RunAsync(_consumerStop.Token);
    }

    public long FailedCount => Rig.Get<EventConsumer>().FailedCount;

    public void EnqueueLdap(int count) => PortalLossDriver.EnqueueLdap(Rig, count);

    public void EnqueueRpc(int count) => PortalLossDriver.EnqueueRpc(Rig, count);

    public bool WaitForQueueEmpty() => PortalRig.WaitUntil(() => Rig.Get<EventMemoryQueue>().Count == 0);

    /// <summary>포털이 health를 요청하고 받은 응답(마지막 health 메시지)을 돌려준다.</summary>
    public string AskHealth()
    {
        var connection = Rig.Portal.Latest!;
        var before = connection.Sent.Count(text => PortalProbe.Type(text) == "health");
        connection.Inject("""{"messageType":"health"}""");
        Assert.True(PortalRig.WaitUntil(() => connection.Sent.Count(text => PortalProbe.Type(text) == "health") > before), "health 응답이 오지 않았습니다");
        return connection.Sent.Last(text => PortalProbe.Type(text) == "health");
    }

    public void StopConsumer()
    {
        _consumerStop?.Cancel();
        _consumer?.Wait(TimeSpan.FromSeconds(10));
    }

    public void Dispose()
    {
        StopConsumer();
        _consumerStop?.Dispose();
        Rig.Dispose();
    }

    private void Register(IServiceCollection services)
    {
        var fakes = services.Where(descriptor => descriptor.ServiceType == typeof(IEventTransport) && descriptor.ImplementationInstance is FakeEventTransport).ToList();
        foreach (var descriptor in fakes)
        {
            services.Remove(descriptor);
        }

        services.AddSingleton<ICollectorLinkFactory>(Links);
        services.AddSingleton<ICollectorListClient>(PortalWatch);
        WatchDiscoverySchedule(services);
    }

    private void WatchDiscoverySchedule(IServiceCollection services)
    {
        var product = services.LastOrDefault(descriptor => descriptor.ServiceType == typeof(CollectorDiscoverySchedule) && descriptor.ImplementationFactory is not null);
        if (product is null)
        {
            return;
        }

        services.Add(ServiceDescriptor.Singleton(provider =>
        {
            var schedule = (CollectorDiscoverySchedule)product.ImplementationFactory!(provider);
            DiscoveryClock = new WatchedDiscoveryClock(schedule.Clock);
            return schedule with { Clock = DiscoveryClock };
        }));
    }
}

/// <summary>포털 REST 모의에 씌워 같은 순간에 진행 중인 요청 수의 최댓값을 잰다.</summary>
public sealed class WatchedCollectorPortal : ICollectorListClient
{
    private readonly MemoryCollectorPortal _inner;
    private int _inFlight;
    private int _maxInFlight;

    public WatchedCollectorPortal(MemoryCollectorPortal inner)
    {
        _inner = inner;
    }

    public int MaxInFlight => Volatile.Read(ref _maxInFlight);

    public async Task<CollectorListResponse> GetAsync(CollectorListRequest request, CancellationToken cancellationToken)
    {
        var now = Interlocked.Increment(ref _inFlight);
        int seen;
        while (now > (seen = Volatile.Read(ref _maxInFlight)) && Interlocked.CompareExchange(ref _maxInFlight, now, seen) != seen)
        {
        }

        try
        {
            return await _inner.GetAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }
}
