using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>
/// 주입 조사 상태 사유(RPC-002 3.5절). 계약: <c>InjectionReasonTexts.NotInjected(IReadOnlyList&lt;RpcProcess&gt;)</c>·<c>StatusUnknown(string cause)</c>(public static),
/// 자리 <c>StatusReasonSlot.RpcInjectionStatusUnknown</c>·<c>RpcNotInjected</c>(<c>RpcRulesNotApplied</c> 뒤, 이 순서). 결과 처리는 <c>ProbeOutcomeRecorder.Record(ScanResult)</c>.
/// </summary>
public sealed class InjectionReasonTests : IAsyncDisposable
{
    private const string Prefix = "RPC protection not injected: ";
    private const string ListFailure = "프로세스 목록을 읽지 못했습니다 (오류 5)";

    private readonly ProbeRig _rig = new();

    public ValueTask DisposeAsync() => _rig.DisposeAsync();

    // Scenario: RPC-002/S-22 확정 공백 2개의 사유
    [Fact]
    [Trait("Scenario", "RPC-002/S-22")]
    public void NotInjected_TwoGaps_ListedByPid()
    {
        var gaps = new[] { new RpcProcess("svchost.exe", 2210), new RpcProcess("spoolsv.exe", 1234) };

        var reason = InjectionReasonTexts.NotInjected(gaps);

        Assert.Equal($"{Prefix}spoolsv.exe(1234), svchost.exe(2210)", reason);
    }

    // Scenario: RPC-002/S-23 5개를 넘으면 나머지 수를 붙인다
    [Theory]
    [Trait("Scenario", "RPC-002/S-23")]
    [InlineData(5, "p101.exe(101), p102.exe(102), p103.exe(103), p104.exe(104), p105.exe(105)")]
    [InlineData(7, "p101.exe(101), p102.exe(102), p103.exe(103), p104.exe(104), p105.exe(105) (+2 more)")]
    public void NotInjected_MoreThanFiveGaps_AppendsRemainingCount(int count, string listed)
    {
        var gaps = Enumerable.Range(101, count).Select(pid => new RpcProcess($"p{pid}.exe", pid)).ToList();

        var reason = InjectionReasonTexts.NotInjected(gaps);

        Assert.Equal(Prefix + listed, reason);
    }

    // Scenario: RPC-002/S-55 이름이 빈 확정 공백은 물음표로 적는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-55")]
    public void NotInjected_EmptyName_IsWrittenAsQuestionMark()
    {
        var reason = InjectionReasonTexts.NotInjected([new RpcProcess(string.Empty, 1234)]);

        Assert.Equal($"{Prefix}?(1234)", reason);
    }

    // Scenario: RPC-002/S-24 조사 실패는 모름 사유를 켜고 공백 사유를 끈다
    [Fact]
    [Trait("Scenario", "RPC-002/S-24")]
    public void Record_FailureAfterGapReason_TurnsUnknownOnAndGapOff()
    {
        GivenGapReasonIsOn();

        _rig.Recorder.Record(ScanResult.Failure(ListFailure));

        Assert.Equal($"RPC injection status unknown: {ListFailure}", _rig.Unknown);
        Assert.Null(_rig.Gap);
        Assert.Equal([$"RPC injection status unknown: {ListFailure}"], _rig.Reasons.Current);
    }

    // Scenario: RPC-002/S-26 protected, wow64, unreadable은 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-26")]
    public void Record_OnlyProtectedWow64Unreadable_TurnsNoReasonOn()
    {
        _rig.Recorder.Record(ProbeSamples.WithCounts(injected: 0, missing: 0, others: 3));
        _rig.Recorder.Record(ProbeSamples.WithCounts(injected: 0, missing: 0, others: 3));

        Assert.Empty(_rig.Reasons.Current);
    }

    // Scenario: RPC-002/S-27 공백이 사라지면 사유가 저절로 꺼진다
    [Fact]
    [Trait("Scenario", "RPC-002/S-27")]
    public void Record_GapDisappears_GapReasonTurnsOff()
    {
        GivenGapReasonIsOn();

        _rig.Recorder.Record(ProbeSamples.Nothing());

        Assert.Null(_rig.Gap);
    }

    // Scenario: RPC-002/S-28 캐시가 내놓는 주입 수
    [Theory]
    [Trait("Scenario", "RPC-002/S-28")]
    [InlineData("success", 41, 2)]
    [InlineData("failure", null, null)]
    [InlineData("none", null, null)]
    public void Cache_Counts_AreNullUnlessLastScanSucceeded(string state, int? injected, int? missing)
    {
        var cache = new InjectionProbeCache();
        if (state == "success")
        {
            cache.Replace(ProbeSamples.WithCounts(injected: 41, missing: 2, others: 0), _rig.Clock.GetUtcNow());
        }
        else if (state == "failure")
        {
            cache.Replace(ScanResult.Failure(ListFailure), _rig.Clock.GetUtcNow());
        }

        Assert.Equal(injected, cache.InjectedCount);
        Assert.Equal(missing, cache.MissingCount);
    }

    // Scenario: RPC-002/S-57 확정 공백 사유는 RPC 적용 실패 사유 뒤에 놓인다
    [Fact]
    [Trait("Scenario", "RPC-002/S-57")]
    public void Reasons_GapAndAppliedFailure_AppliedFailureComesFirst()
    {
        const string applied = "RPC rules not applied by hook: 해시 불일치 (일련번호 7, 프로세스 spoolsv.exe(1234))";
        const string gap = "RPC protection not injected: spoolsv.exe(1234)";
        _rig.Reasons.Set(StatusReasonSlot.RpcNotInjected, gap);
        _rig.Reasons.Set(StatusReasonSlot.RpcRulesNotApplied, applied);

        var current = _rig.Reasons.Current;

        Assert.Equal([applied, gap], current);
    }

    // Scenario: RPC-002/S-57 확정 공백 사유는 RPC 적용 실패 사유 뒤에 놓인다
    [Fact]
    [Trait("Scenario", "RPC-002/S-57")]
    public void Reasons_UnknownAndGap_UnknownComesFirst()
    {
        const string unknown = "RPC injection status unknown: 조사 중 예외 (InvalidOperationException)";
        const string gap = "RPC protection not injected: spoolsv.exe(1234)";
        _rig.Reasons.Set(StatusReasonSlot.RpcNotInjected, gap);
        _rig.Reasons.Set(StatusReasonSlot.RpcInjectionStatusUnknown, unknown);

        var current = _rig.Reasons.Current;

        Assert.Equal([unknown, gap], current);
    }

    private void GivenGapReasonIsOn()
    {
        _rig.Recorder.Record(ProbeSamples.MissingScan((1234, "spoolsv.exe")));
        _rig.Recorder.Record(ProbeSamples.MissingScan((1234, "spoolsv.exe")));
        Assert.Equal($"{Prefix}spoolsv.exe(1234)", _rig.Gap);
    }
}
