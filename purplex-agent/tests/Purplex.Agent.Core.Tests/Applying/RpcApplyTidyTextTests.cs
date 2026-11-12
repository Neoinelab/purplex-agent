using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>줄에서 온 Reason·ProcessName은 다듬어서 로그와 상태 사유에 넣는다(RPC-001 BR-67). 빈도 제한 없이 추적기만으로 본다.</summary>
public sealed class RpcApplyTidyTextTests
{
    private const string Prefix = "RPC rules not applied by hook: ";
    private const string Hash7 = "00c1a2b3d4e5f607";

    private static readonly RpcPublishedDocument Doc7 = new(7, Hash7, 2);

    private readonly ListAgentLog _log = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());
    private readonly RpcApplyTracker _tracker;

    public RpcApplyTidyTextTests()
    {
        _tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = _reasons, Log = _log });
        _tracker.DocumentWritten(Doc7);
    }

    public static TheoryData<string, string> Names => new()
    {
        { "a\nb.exe", "a\\u000Ab.exe" },
        { new string('n', 300), new string('n', 256) + "…" },
    };

    public static TheoryData<int, string> ReasonLengths => new()
    {
        { 256, new string('r', 256) },
        { 300, new string('r', 256) + "…" },
        { 4_000_000, new string('r', 256) + "…" },
    };

    private string? Reason => _reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

    // Scenario: RPC-001/S-72 줄바꿈이 든 거부 이유는 로그와 상태 사유에 \u000A로 들어간다
    [Fact]
    [Trait("Scenario", "RPC-001/S-72")]
    public void HandleReport_RejectionReasonWithLineBreak_EntersLogAndReasonAsEscapedText()
    {
        var process = new RpcProcess("spoolsv.exe", 2048);

        _tracker.HandleReport(RpcEvents.Rejected(process, Doc7, "줄1\n2026-11-10 [INF] RPC 규칙 문서를 적용했습니다"));

        var where = $"일련번호 7, 해시 {Hash7}, 프로세스 spoolsv.exe(2048)";
        var shown = "줄1\\u000A2026-11-10 [INF] RPC 규칙 문서를 적용했습니다";
        var warning = Assert.Single(_log.Warnings);
        Assert.Equal($"RPC 규칙 문서를 프로세스가 거부했습니다 ({where}): {shown}", warning);
        Assert.DoesNotContain('\n', warning);
        Assert.Equal($"{Prefix}DLL이 거부함 ({where}): {shown}", Reason);
    }

    // Scenario: RPC-001/S-73 긴 거부 이유는 256 코드 단위로 잘라 로그와 상태 사유에 넣는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-73")]
    [MemberData(nameof(ReasonLengths))]
    public void HandleReport_LongRejectionReason_CutsAtTwoHundredFiftySixUnits(int length, string tail)
    {
        var process = new RpcProcess("spoolsv.exe", 2048);

        _tracker.HandleReport(RpcEvents.Rejected(process, Doc7, new string('r', length)));

        var where = $"일련번호 7, 해시 {Hash7}, 프로세스 spoolsv.exe(2048)";
        Assert.Equal([$"RPC 규칙 문서를 프로세스가 거부했습니다 ({where}): {tail}"], _log.Warnings);
        Assert.Equal($"{Prefix}DLL이 거부함 ({where}): {tail}", Reason);
    }

    // Scenario: RPC-001/S-74 줄에서 온 프로세스 이름은 다듬어 로그와 프로세스 목록에 적는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-74")]
    [MemberData(nameof(Names))]
    public void HandleReport_ProcessNameWithControlOrLongText_ShowsTidiedNameInLogAndList(string name, string shown)
    {
        var report = RpcEvents.Updated(new RpcProcess(name, 3000), Doc7) with { RuleCount = 3 };

        _tracker.HandleReport(report);

        Assert.Equal([$"RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 {shown}(3000))"], _log.Warnings);
        Assert.Equal($"{Prefix}해시 불일치 (일련번호 7, 프로세스 {shown}(3000))", Reason);
    }
}
