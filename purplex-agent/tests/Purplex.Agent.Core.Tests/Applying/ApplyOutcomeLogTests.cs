using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// 2a 마무리(BR-67~69). 되돌리지 못한 일 로그의 계약: <c>new ApplyOutcomeLogger(IAgentLog).Log(ApplyOutcome)</c>가
/// <c>Notes</c> 한 줄마다 경고 로그 한 줄 "규칙 되돌리기를 끝내지 못했습니다: &lt;표시&gt;"를 남긴다.
/// </summary>
public sealed class ApplyOutcomeLogTests
{
    private const string WriteFailure = @"객체 소유자가 허용되지 않습니다 (Global\PurplexLdapRules)";
    private const string WriteFailureLog = "후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: " + WriteFailure;

    // Scenario: LDAP-002/S-67 공유 메모리 쓰기 실패 경고는 정확히 한 번 남는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-67")]
    public void Publish_OperatorEditWriteFails_LogsWriteFailureWarningExactlyOnce()
    {
        var rig = new TrackerRig(firstSequence: 1);
        rig.Effects.WriteError = WriteFailure;

        rig.Tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);

        var warnings = rig.Log.Warnings.Where(line => line.StartsWith("후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: ", StringComparison.Ordinal));
        Assert.Equal([WriteFailureLog], warnings);
    }

    // Scenario: LDAP-002/S-68 되돌림 쓰기가 실패해도 경고를 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-68")]
    public void Publish_RollbackWriteFailsWhileReasonAlreadySet_StillLogsWriteFailureWarning()
    {
        var rig = new TrackerRig(firstSequence: 1);
        rig.PublishAndConfirm(Documents.A);
        var rejected = rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);
        rig.Effects.WriteError = WriteFailure;

        rig.Reject(Documents.B, rejected.Sequence);

        Assert.Contains(WriteFailureLog, rig.Log.Warnings);
        Assert.NotNull(rig.Reason);
    }

    // Scenario: LDAP-002/S-69 되돌리지 못한 일을 로그에 남긴다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-69")]
    [InlineData("파일을 되돌리지 못함")]
    [InlineData("공유 메모리를 되돌리지 못함")]
    public void Log_OutcomeWithUnrestoredWork_WarnsOneLinePerNote(string note)
    {
        var log = new ListAgentLog();
        var outcome = new ApplyOutcome(ApplyResult.Rejected) { Notes = [note] };

        new ApplyOutcomeLogger(log).Log(outcome);

        Assert.Equal([$"규칙 되돌리기를 끝내지 못했습니다: {note}"], log.Warnings);
    }
}
