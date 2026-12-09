using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.Portal;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>포털 시험이 정하는 실행 환경.</summary>
public sealed record PortalRigOptions
{
    public string Mode { get; init; } = "Both";

    public bool IsService { get; init; } = true;

    public string Account { get; init; } = "SYSTEM";

    public bool RealLoops { get; init; }

    /// <summary>토큰 파일을 읽은 결과. 기본은 "  tok-9f3a-SECRET \n"(앞뒤 공백 포함)이다.</summary>
    public PortalTokenFileRead Token { get; init; } = PortalTokenFileRead.Decrypted("  " + PortalSamples.TokenText + " \n");

    /// <summary>Agent 구역 설정(키 이름만).</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    /// <summary>값이 있으면 가짜 시계를 이 시각으로 맞추고 시작한다.</summary>
    public DateTimeOffset? StartAt { get; init; }

    /// <summary>값이 있으면 이벤트 전송 창구를 이것으로 바꾼다.</summary>
    public IEventTransport? Transport { get; init; }

    /// <summary>참이면 "제거 중" 입력에 가짜를 끼우지 않고 실제 조립이 제거 표시 파일을 읽게 한다(INS-003).</summary>
    public bool RealUninstallState { get; init; }

    /// <summary>참이면 규칙 검증·정규화에 Fake를 끼우지 않고 실제 purplex-rules.dll을 쓴다(PORTAL-002 규칙 배포 시험).</summary>
    public bool RealRules { get; init; }

    /// <summary>포털 Fake 등록이 끝난 뒤 불러 등록을 더하거나 덮는다(PORTAL-002 규칙 배포 시험의 Fake).</summary>
    public Action<IServiceCollection>? Customize { get; init; }

    /// <summary>값이 있으면 LSASS·RPC 주입 시도를 이 대역으로 바꾼다.</summary>
    public Purplex.Agent.Core.Startup.IInjectionAttempt? InjectionAttempt { get; init; }

    /// <summary>값이 있으면 호스트 로거가 받는 곳에 이것도 더한다(실제 로그 파일을 보는 PORTAL-003 시험).</summary>
    public Serilog.Core.ILogEventSink? ExtraSink { get; init; }
}

/// <summary>
/// 실제 호스트 조립(<see cref="StartPathRig"/>) 위에 포털 Fake 묶음을 얹은 시험 도구. 시간은 가짜 시계로만 옮기고,
/// 초마다 짧게 쉬어 대기 중이던 작업이 다음 타이머를 만들 틈을 준다. 기대하는 조립: 서비스 모드이면 IPortalConnector를 쓰는 포털 연결 서비스가
/// 안전 잠금 결과와 관계없이 등록된다(PORTAL-001 BR-60·BR-61).
/// </summary>
public sealed class PortalRig : IDisposable
{
    private readonly PortalFakeSet _fakes;
    private readonly StartPathRig _inner;
    private bool _built;

    public PortalRig(PortalRigOptions? options = null)
    {
        options ??= new PortalRigOptions();
        var holder = new FakeSetHolder();
        _inner = new StartPathRig(new RigOptions
        {
            Mode = options.Mode,
            IsService = options.IsService,
            Account = options.Account,
            RealLoops = options.RealLoops,
            Settings = options.Settings,
            RealRules = options.RealRules,
            Customize = services =>
            {
                holder.Value!.Register(services);
                options.Customize?.Invoke(services);
            },
            ExtraSink = holder.Sink,
            InjectionAttempt = options.InjectionAttempt,
        });
        _fakes = new PortalFakeSet(_inner.Clock, _inner.Order, options.Token) { Transport = options.Transport, KeepRealUninstallState = options.RealUninstallState };
        holder.Value = _fakes;
        if (options.StartAt is { } startAt)
        {
            _inner.Clock.SetUtcNow(startAt);
        }

        holder.Sink.Target = options.ExtraSink is null ? _fakes.Log : new TeeLogSink(options.ExtraSink, _fakes.Log);
    }

    public StartPathRig Host => _inner;

    public MemoryPortal Portal => _fakes.Portal;

    public FakePortalTokenFile Token => _fakes.Token;

    public PortalLog Log => _fakes.Log;

    public Purplex.Agent.Core.Tests.Fakes.Portal.MemoryCollectorPortal Collectors => _fakes.Collectors;

    public FixedPortalRandom Random => _fakes.Random;

    public FixedAgentIp Ip => _fakes.Ip;

    public FixedUninstallState Uninstall => _fakes.Uninstall;

    public FakeResourceMeter Meter => _fakes.Meter;

    public ManualTimeProvider Clock => _inner.Clock;

    public CallOrder Order => _inner.Order;

    public string TokenPath => Path.Combine(_inner.ProgramData, ".portal-token");

    public IReadOnlyList<string> Reasons => _inner.Get<StatusReasons>().Current;

    /// <summary>호스트를 만들되 시작하지 않는다. 시작 전에 컨테이너의 객체를 만져야 할 때 쓴다.</summary>
    public void Build()
    {
        if (!_built)
        {
            _built = true;
            _inner.Build();
        }
    }

    public T Get<T>()
        where T : notnull
    {
        Build();
        return _inner.Get<T>();
    }

    public Task StartAsync()
    {
        Build();
        return _inner.StartAsync();
    }

    /// <summary>가짜 시계를 옮긴다. 1초(또는 남은 만큼)씩 옮기고 매번 짧게 쉰다.</summary>
    public void Advance(TimeSpan amount)
    {
        var remaining = amount;
        while (remaining > TimeSpan.Zero)
        {
            var step = remaining > TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : remaining;
            _inner.Clock.Advance(step);
            remaining -= step;
            Thread.Sleep(30);
        }
    }

    /// <summary>타이머 수, 핸드셰이크, 보낸 메시지, 로그 줄이 연달아 변하지 않을 때까지 기다린다. 시계를 옮긴 뒤 깨어난 코드가 일을 마치게 하는 용도다.</summary>
    public void Settle()
    {
        var last = (-1, -1, -1, -1);
        var stable = 0;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (stable < 5 && DateTime.UtcNow < deadline)
        {
            var connections = Portal.Connections;
            var current = (Clock.ActiveTimerCount, Portal.Handshakes.Count, connections.Sum(connection => connection.Sent.Count), Log.Lines.Count);
            stable = current == last ? stable + 1 : 0;
            last = current;
            Thread.Sleep(5);
        }
    }

    public void AdvanceSeconds(double seconds) => Advance(TimeSpan.FromSeconds(seconds));

    public static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(20));

    /// <summary>연결이 <paramref name="count"/>번 열리고 마지막 연결이 첫 메시지(register)를 보낼 때까지 기다린다.</summary>
    public bool WaitForConnection(int count = 1) =>
        WaitUntil(() => Portal.Connections.Count >= count && Portal.Connections[count - 1].Sent.Count >= 1);

    public bool WaitForHandshakes(int count) => WaitUntil(() => Portal.Handshakes.Count >= count);

    /// <summary>시작하고 첫 연결이 register까지 끝나기를 기다린다.</summary>
    public async Task StartConnectedAsync()
    {
        await StartAsync();
        Assert.True(WaitForConnection(), "첫 연결과 register가 오지 않았습니다");
    }

    public Task BeginStop()
    {
        return _inner.BeginStop();
    }

    /// <summary>멈추고, 끝날 때까지 가짜 시계를 옮기지 않은 채 기다린다. 끝나지 않으면 false.</summary>
    public bool StopWithoutAdvancing()
    {
        var stop = BeginStop();
        return stop.Wait(TimeSpan.FromSeconds(10));
    }

    public void Dispose() => _inner.Dispose();

    /// <summary>시험 도구가 컨테이너를 만들 때 쓸 묶음과 로그 받는 곳을 늦게 이어 주는 자리.</summary>
    private sealed class FakeSetHolder
    {
        public PortalFakeSet? Value { get; set; }

        public ForwardingSink Sink { get; } = new();
    }
}
