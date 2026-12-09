using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Features;

/// <summary>
/// Feature: 에이전트는 DLL이 없는 RPC 프로세스에 3번까지 주입을 시도한다(PORTAL-004 BR-45~BR-52).
/// 주입 작업, 정기 조사, 적용 추적기, 시도 기록은 실제 객체이고 주입 시도와 프로세스 정보만 가짜다.
/// </summary>
public sealed class RpcReinjectionFeature
{
    private const string LsassPath = @"C:\Windows\System32\lsass.exe";

    private static readonly AttemptResult OpenDenied = AttemptResult.Failure(AttemptSteps.OpenTarget, 5);

    // Scenario: PORTAL-004/S-33 확실한 실패는 정기 조사마다 한 번씩 모두 3번까지 시도한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-33")]
    public async Task Probe_CertainFailureEveryTime_AttemptsThreeTimesInTotal()
    {
        // Given
        var attempt = new PidAttempt();
        attempt.Returns(101, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
        await using var scene = await Scene.StartedAsync(attempt, 60);
        scene.Notify(101);
        // When
        scene.Rescan();
        scene.Rescan();
        scene.Rescan();
        // Then
        Assert.Equal(3, attempt.CountOf(101));
        Assert.Contains("RPC DLL 주입을 다시 시도합니다 (svc101.exe(101), 2/3번째)", scene.Rig.Log.Infos);
        Assert.Contains("RPC DLL 주입을 다시 시도합니다 (svc101.exe(101), 3/3번째)", scene.Rig.Log.Infos);
        Assert.Single(scene.Rig.Log.Warnings, "RPC DLL 주입을 3번 모두 실패해 더 시도하지 않습니다 (svc101.exe(101), 단계 스레드 만들기, 오류 5)");
    }

    // Scenario: PORTAL-004/S-34 결과를 알 수 없는 실패와 LSASS는 다시 시도하지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-34")]
    [InlineData("30초 초과")]
    [InlineData("모듈 목록 읽기 실패")]
    [InlineData("예외")]
    [InlineData("lsass.exe")]
    public async Task Probe_UnknownOutcomeOrLsass_IsNotRetried(string outcome)
    {
        // Given: 견줄 대상 svc900은 확실한 실패라 다시 시도되어야 한다.
        const int Target = 712;
        var attempt = new PidAttempt();
        attempt.Returns(900, OpenDenied);
        if (outcome == "예외")
        {
            attempt.Throws(Target, new IOException("비밀 경로"));
        }
        else
        {
            attempt.Returns(Target, outcome switch
            {
                "30초 초과" => AttemptResult.Failure(AttemptSteps.WaitThread, 258),
                "모듈 목록 읽기 실패" => AttemptResult.Failure(AttemptSteps.ReadModules, 5),
                _ => OpenDenied,
            });
        }

        await using var scene = await Scene.StartedAsync(attempt, 60);
        var name = outcome == "lsass.exe" ? "lsass.exe" : "svc712.exe";
        var detail = outcome == "lsass.exe" ? ProbeSamples.Missing() with { ImagePath = LsassPath } : ProbeSamples.Missing();
        scene.Rig.Processes.Add(Target, name, detail);
        scene.Rig.Job.Offer(new ProcessEntry(Target, name));
        scene.Notify(900);
        // When
        scene.Rescan();
        scene.Rescan();
        // Then
        Assert.Equal((1, 3), (attempt.CountOf(Target), attempt.CountOf(900)));
        Assert.DoesNotContain(scene.Rig.Log.All, line => line.Contains("비밀 경로", StringComparison.Ordinal));
    }

    // Scenario: PORTAL-004/S-35 정기 조사가 아닌 후보와 조사를 끈 경우는 다시 시도하지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-35")]
    [InlineData(60)]
    [InlineData(0)]
    public async Task Notify_AlreadyFailedProcess_IsNotRetried(int interval)
    {
        // Given
        var attempt = new PidAttempt();
        attempt.Returns(101, OpenDenied);
        await using var scene = await Scene.StartedAsync(attempt, interval);
        scene.Notify(101);
        // When
        scene.Rig.Source.Publish(101);
        scene.Rig.Source.Publish(101);
        scene.WaitForQueue();
        // Then
        Assert.Equal(1, attempt.CountOf(101));
        if (interval > 0)
        {
            // 같은 프로세스를 정기 조사가 보내면 다시 시도한다. 위의 결과가 후보의 출처 때문임을 보인다.
            scene.Rescan();
            Assert.Equal(2, attempt.CountOf(101));
        }
    }

    // Scenario: PORTAL-004/S-35 정기 조사가 아닌 후보와 조사를 끈 경우는 다시 시도하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-35")]
    public async Task InitialSweep_AlreadyFailedProcess_IsNotRetried()
    {
        // Given: 첫 시도의 실패가 이미 시도 기록에 있다.
        var attempt = new PidAttempt();
        attempt.Returns(101, OpenDenied);
        await using var scene = Scene.Create(attempt, 60);
        scene.Rig.Add(101);
        scene.Rig.Ledger.Record(new RpcAttemptEnd(new RpcProcess("svc101.exe", 101), 1, scene.Rig.Clock.GetUtcNow()) { Result = OpenDenied });
        // When
        await scene.StartAsync();
        scene.WaitForQueue();
        // Then
        Assert.Equal(0, attempt.CountOf(101));
        scene.Rescan();
        Assert.Equal(1, attempt.CountOf(101));
    }

    // Scenario: PORTAL-004/S-36 정기 조사 한 번에 같은 프로세스는 한 번만 시도한다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-36")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Queue_ScanAndNotificationMergedForOneProcess_AttemptsOnceMore(bool notificationFirst)
    {
        // Given: 다른 프로세스의 시도가 끝나지 않아 후보가 대기열에 머문다.
        var attempt = new PidAttempt();
        attempt.Returns(101, OpenDenied);
        await using var scene = await Scene.StartedAsync(attempt, 60);
        scene.Notify(101);
        const int Blocker = 800;
        attempt.Hold(Blocker);
        scene.Rig.Add(Blocker);
        scene.Rig.Source.Publish(Blocker);
        Assert.True(attempt.Held.Wait(TimeSpan.FromSeconds(5)));
        // When
        if (notificationFirst)
        {
            scene.Rig.Source.Publish(101);
            scene.Probe.Tick(60);
        }
        else
        {
            scene.Probe.Tick(60);
            scene.Rig.Source.Publish(101);
        }

        attempt.Release();
        scene.WaitForQueue();
        // Then
        Assert.Equal(2, attempt.CountOf(101));
    }

    // Scenario: PORTAL-004/S-37 로드한 DLL이 스스로 빠지면 다시 시도한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-37")]
    public async Task Probe_LoadedDllRemovedItself_WaitsThenAttemptsAgain()
    {
        // Given
        var attempt = new PidAttempt();
        await using var scene = await Scene.StartedAsync(attempt, 60);
        var process = new RpcProcess("svc101.exe", 101);
        scene.Rig.Tracker.DocumentWritten(new RpcPublishedDocument(9, "0123456789abcdef", 1));
        scene.Notify(101);
        // 시도 결과는 호출이 끝난 뒤에 기록되므로, 뒤의 후보까지 처리된 다음에 기록을 읽는다.
        scene.WaitForQueue();
        scene.Rig.Tracker.HandleReport(RpcEvents.Removed(process, "후킹을 시작하지 못했습니다"));
        var before = Assert.Single(RpcNotAppliedItems.Build(new RpcNotAppliedFacts
        {
            Apply = scene.Rig.Tracker.Snapshot,
            Probe = new ProbeSnapshot(
                ScanResult.Success([new ClassifiedProcess(ProcessClass.Missing, process) { CreationTime = 1 }]),
                scene.Rig.Clock.GetUtcNow()),
            Attempts = scene.Rig.Ledger.Snapshot,
        }));
        // When
        scene.Rescan();
        // Then
        Assert.Equal(2, attempt.CountOf(101));
        Assert.Equal(
            ("waiting", 1, "주입을 다시 시도합니다 (DLL이 보호를 해제했습니다 (후킹을 시작하지 못했습니다))"),
            (before.Reason, before.Attempts, before.Detail));
    }

    /// <summary>주입 작업과 정기 조사를 가짜 시계 위에서 돌리는 장면. 감시용 프로세스로 대기열이 비워졌음을 확인한다.</summary>
    private sealed class Scene : IAsyncDisposable
    {
        private readonly PidAttempt _attempt;
        private int _sentinel = 2000;

        private Scene(PidAttempt attempt, int interval)
        {
            _attempt = attempt;
            Rig = new RpcJobRig(new RpcJobRigOptions { ProbeIntervalSec = interval, Attempt = attempt });
            Probe = new ProbeClockDriver(Rig.Clock, Rig.Processes, Rig.Recorder.Cache);
            Interval = interval;
        }

        public RpcJobRig Rig { get; }

        public ProbeClockDriver Probe { get; }

        private int Interval { get; }

        public static Scene Create(PidAttempt attempt, int interval) => new(attempt, interval);

        public static async Task<Scene> StartedAsync(PidAttempt attempt, int interval)
        {
            var scene = new Scene(attempt, interval);
            await scene.StartAsync();
            return scene;
        }

        public Task StartAsync()
        {
            Rig.Start();
            RpcJobRig.Until(() => Rig.Processes.CompletedLists >= 1);
            if (Interval > 0)
            {
                Probe.WaitUntilArmed();
            }

            return Task.CompletedTask;
        }

        /// <summary>새 프로세스를 알리고 첫 시도가 일어날 때까지 기다린다.</summary>
        public void Notify(int processId)
        {
            Rig.Add(processId);
            Rig.Source.Publish(processId);
            RpcJobRig.Until(() => _attempt.CountOf(processId) >= 1);
        }

        /// <summary>대기열은 들어온 순서대로 처리하므로, 뒤에 넣은 감시용 프로세스가 시도되면 앞의 후보는 끝난 것이다.</summary>
        public void WaitForQueue() => Notify(++_sentinel);

        public void Rescan()
        {
            Probe.Tick(60);
            WaitForQueue();
        }

        public async ValueTask DisposeAsync()
        {
            _attempt.Release();
            await Rig.DisposeAsync();
            // 주입 작업이 멈춘 뒤에 해제해야 시도 중인 호출이 해제된 신호를 만지지 않는다.
            _attempt.Dispose();
        }
    }
}
