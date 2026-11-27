using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Fakes.Portal;

/// <summary>토큰 파일 읽기 결과를 테스트가 정하는 가짜. 읽은 횟수를 센다(PORTAL-001 BR-64).</summary>
public sealed class FakePortalTokenFile : IPortalTokenFile
{
    private readonly PortalTokenFileRead _result;
    private readonly CallOrder? _order;
    private int _reads;

    public FakePortalTokenFile(PortalTokenFileRead result, CallOrder? order = null)
    {
        _result = result;
        _order = order;
    }

    public int Reads => Volatile.Read(ref _reads);

    public PortalTokenFileRead Read()
    {
        Interlocked.Increment(ref _reads);
        _order?.Add("토큰 읽기");
        return _result;
    }
}

/// <summary>테스트가 정한 값을 돌려주는 난수. 따로 정하지 않으면 늘 0.5다.</summary>
public sealed class FixedPortalRandom : IPortalRandom
{
    public double Value { get; set; } = 0.5;

    public double Next() => Value;
}

/// <summary>에이전트 IP 원천 가짜.</summary>
public sealed class FixedAgentIp : IAgentIpSource
{
    public string Address { get; set; } = "10.0.70.5";

    public string Local(string portalHost) => Address;
}

/// <summary>"제거 중" 입력 가짜(BR-58). 기본은 제거 아님이다.</summary>
public sealed class FixedUninstallState : IUninstallState
{
    public bool IsUninstalling { get; set; }
}

/// <summary>
/// 사용률 원천 가짜. <see cref="DiskScript"/>의 항목이 <see cref="Exception"/>이면 그 예외를 던지고 <see cref="DiskSpace"/>이면 돌려준다.
/// 항목을 다 쓰면 마지막 항목을 되풀이한다.
/// </summary>
public sealed class FakeResourceMeter : IResourceMeter
{
    private int _diskCalls;

    public object[] DiskScript { get; set; } = [new DiskSpace(100L << 30, 25L << 30)];

    public DateTimeOffset ProcessStartedAt { get; set; } = new(2026, 11, 5, 0, 0, 0, TimeSpan.Zero);

    public int LogicalProcessors => 4;

    public TimeSpan ProcessorTime() => TimeSpan.FromSeconds(1);

    public MemoryUse Memory() => new(512L << 20, 16384L << 20);

    public DiskSpace Disk()
    {
        var item = DiskScript[Math.Min(_diskCalls++, DiskScript.Length - 1)];
        return item is Exception exception ? throw exception : (DiskSpace)item;
    }
}
