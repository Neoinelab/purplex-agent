using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 새 주입 경로와 재연결 경로를 Fake 포트와 Fake 시계로 조립하는 시험 도구. 생성자 계약(모두 Core.Startup):
/// <c>PathServices(TimeProvider Clock, IAgentLog Log, StatusReasons Reasons)</c>,
/// <c>CrashMarkerKeeper(ICrashMarkerFile file, PathServices services)</c>, <c>ProtectionWaiter(PathServices services)</c>,
/// <c>NewPathPorts(IInjectionAttempt Attempt, CrashMarkerKeeper Marker, ProtectionWaiter Waiter)</c>,
/// <c>NewInjectionPath(NewPathPorts ports, PathServices services)</c>, <c>ReconnectPath(CrashMarkerKeeper marker, ProtectionWaiter waiter, PathServices services)</c>.
/// PORTAL-004: <c>PathServices.Journal</c>(<c>LsassInjectionJournal?</c>)에 두 경로와 대기 판단이 주입 상황을 적는다.
/// </summary>
internal sealed class PathRig
{
    public const string InjectionPrefix = "DLL not injected into LSASS: ";

    public PathRig(FakeCrashMarkerFile marker, FakeInjectionAttempt attempt)
    {
        Marker = marker;
        Attempt = attempt;
        Journal = new LsassInjectionJournal(Clock);
        Services = new PathServices(Clock, Log, Reasons) { Journal = Journal };
        Keeper = new CrashMarkerKeeper(marker, Services);
        Waiter = new ProtectionWaiter(Services);
        NewPath = new NewInjectionPath(new NewPathPorts(attempt, Keeper, Waiter), Services);
        Reconnect = new ReconnectPath(Keeper, Waiter, Services);
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public StatusReasons Reasons { get; } = new(new ListAgentLog());

    /// <summary>LSASS 주입 상황 기록(PORTAL-004 BR-27의 1~6줄 재료).</summary>
    public LsassInjectionJournal Journal { get; }

    public FakeCrashMarkerFile Marker { get; }

    public FakeInjectionAttempt Attempt { get; }

    public PathServices Services { get; }

    public CrashMarkerKeeper Keeper { get; }

    public ProtectionWaiter Waiter { get; }

    public NewInjectionPath NewPath { get; }

    public ReconnectPath Reconnect { get; }

    public InjectionRequest Request { get; } = new(1234, @"C:\TestApp\purplex-ldap.dll");

    public string? InjectionReason => Reasons.Get(StatusReasonSlot.Injection);

    /// <summary>작업이 끝날 때까지 가짜 시계를 1초씩 옮긴다. 가짜로 600초(10분)를 넘기면 포기한다.</summary>
    public T Drive<T>(Task<T> task)
    {
        for (var second = 0; second < 600 && !task.Wait(TimeSpan.FromMilliseconds(20)); second++)
        {
            Clock.Advance(TimeSpan.FromSeconds(1));
        }

        return task.Wait(TimeSpan.FromSeconds(10)) ? task.Result : throw new TimeoutException("작업이 끝나지 않았습니다");
    }
}
