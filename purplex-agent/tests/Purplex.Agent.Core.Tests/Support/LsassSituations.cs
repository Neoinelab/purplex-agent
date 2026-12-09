using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// PORTAL-004 S-22의 LSASS 주입 상황을 실제 시작 경로로 만들어 그 순간의 주입 상황 기록을 돌려준다.
/// 계약(Core.Startup): <c>LsassInjectionJournal(TimeProvider)</c>, <c>LsassInjectionSnapshot Latest</c>, <c>void Skip(string cause)</c>
/// (시작 경로 밖에서 안전 잠금이 거절한 일을 적는 입구).
/// </summary>
internal static class LsassSituations
{
    public static LsassInjectionSnapshot Create(string situation) => situation switch
    {
        "실행 계정이 SYSTEM이 아님" => NotSystem(),
        "함수 위치를 구하지 못함" => NoOffsets(),
        "LSASS가 RunAsPPL" => Injected(new FakeInjectionAttempt { Protection = ProtectionRead.Yes }),
        "주입 두 번째 시도 중" => DuringSecondAttempt(),
        "주입 3번 실패" => Injected(FakeInjectionAttempt.FailingAt(AttemptSteps.OpenTarget)),
        "protection_added 30초 초과" => WaitedForReport(),
        _ => throw new ArgumentOutOfRangeException(nameof(situation), situation, "모르는 상황"),
    };

    private static LsassInjectionSnapshot NotSystem()
    {
        var journal = new LsassInjectionJournal(new ManualTimeProvider());
        journal.Skip("실행 계정이 SYSTEM이 아닙니다");
        return journal.Latest;
    }

    private static LsassInjectionSnapshot NoOffsets()
    {
        var rig = new StartupRig();
        var selection = new StartupRuleSelection(StartupRuleSource.Empty, null) { OffsetsUnavailable = true };
        rig.Finish(rig.Startup.RunAsync(selection, CancellationToken.None));
        return rig.Path.Journal.Latest;
    }

    private static LsassInjectionSnapshot Injected(FakeInjectionAttempt attempt)
    {
        var path = new PathRig(FakeCrashMarkerFile.WithValue(null), attempt);
        path.Drive(path.NewPath.InjectAsync(path.Request, CancellationToken.None));
        return path.Journal.Latest;
    }

    private static LsassInjectionSnapshot WaitedForReport()
    {
        var path = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());
        path.Drive(path.NewPath.RunAsync(path.Request, CancellationToken.None));
        return path.Journal.Latest;
    }

    private static LsassInjectionSnapshot DuringSecondAttempt()
    {
        var path = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());
        var attempt = new ObservingAttempt(path.Journal);
        var injection = new NewInjectionPath(new NewPathPorts(attempt, path.Keeper, path.Waiter), path.Services);
        path.Drive(injection.InjectAsync(path.Request, CancellationToken.None));
        return attempt.DuringSecond!;
    }

    /// <summary>첫 시도는 실패하고, 두 번째 시도 안에서 그 순간의 기록을 잡아 둔 뒤 성공한다.</summary>
    private sealed class ObservingAttempt(LsassInjectionJournal journal) : IInjectionAttempt
    {
        private int _calls;

        public LsassInjectionSnapshot? DuringSecond { get; private set; }

        public ProtectionRead ReadProtection(InjectionRequest request) => ProtectionRead.No;

        public AttemptResult Run(InjectionRequest request)
        {
            if (++_calls == 1)
            {
                return AttemptResult.Failure(AttemptSteps.OpenTarget, 5);
            }

            DuringSecond = journal.Latest;
            return AttemptResult.Success;
        }
    }
}
