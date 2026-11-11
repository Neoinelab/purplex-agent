using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>확정 공백(RPC-002 3.4절). 계약: <c>ConfirmedGapTracker.Observe(ScanResult)</c>는 이번 조사의 확정 공백(<c>IReadOnlyList&lt;RpcProcess&gt;</c>, PID 오름차순)을 돌려준다.</summary>
public sealed class ConfirmedGapTrackerTests
{
    private static readonly RpcProcess Spooler = new("spoolsv.exe", 1234);
    private readonly ConfirmedGapTracker _tracker = new();

    // Scenario: RPC-002/S-18 한 번 빠진 프로세스는 확정 공백이 아니다
    [Fact]
    [Trait("Scenario", "RPC-002/S-18")]
    public void Observe_FirstTimeMissing_IsNotConfirmed()
    {
        _tracker.Observe(ProbeSamples.Nothing());

        var gaps = _tracker.Observe(ProbeSamples.MissingScan((1234, "spoolsv.exe")));

        Assert.Empty(gaps);
    }

    // Scenario: RPC-002/S-19 두 번 연속 빠진 프로세스만 확정 공백이다
    [Fact]
    [Trait("Scenario", "RPC-002/S-19")]
    public void Observe_MissingTwiceInARow_OnlyThatProcessIsConfirmed()
    {
        _tracker.Observe(ProbeSamples.MissingScan((1234, "spoolsv.exe")));

        var gaps = _tracker.Observe(ProbeSamples.MissingScan((1234, "spoolsv.exe"), (2210, "svchost.exe")));

        Assert.Equal([Spooler], gaps);
    }

    // Scenario: RPC-002/S-19 두 번 연속 빠진 프로세스만 확정 공백이다
    [Fact]
    [Trait("Scenario", "RPC-002/S-19")]
    public void Observe_SameProcessWithNameInOtherCase_IsConfirmed()
    {
        _tracker.Observe(ProbeSamples.MissingScan((1234, "spoolsv.exe")));

        var gaps = _tracker.Observe(ProbeSamples.MissingScan((1234, "SPOOLSV.EXE")));

        Assert.Equal([1234L], gaps.Select(gap => gap.ProcessId));
    }

    // Scenario: RPC-002/S-20 PID가 같아도 이름이 다르면 다른 프로세스다
    [Fact]
    [Trait("Scenario", "RPC-002/S-20")]
    public void Observe_SamePidDifferentName_IsNotConfirmed()
    {
        _tracker.Observe(ProbeSamples.MissingScan((1234, "spoolsv.exe")));

        var gaps = _tracker.Observe(ProbeSamples.MissingScan((1234, "dllhost.exe")));

        Assert.Empty(gaps);
    }

    // Scenario: RPC-002/S-21 조사가 실패하면 다시 두 번 연속이 필요하다
    [Fact]
    [Trait("Scenario", "RPC-002/S-21")]
    public void Observe_FailureBetween_RestartsTheTwoInARowCount()
    {
        _tracker.Observe(ProbeSamples.MissingScan((1234, "spoolsv.exe")));
        _tracker.Observe(ScanResult.Failure("프로세스 목록을 읽지 못했습니다 (오류 5)"));

        var gaps = _tracker.Observe(ProbeSamples.MissingScan((1234, "spoolsv.exe")));

        Assert.Empty(gaps);
    }
}
