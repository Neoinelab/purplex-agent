using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>다시 쓰기와 응답 없음의 로그 문구(PORTAL-004 4.5절 L1·L2). 규칙 문서 내용은 로그에 없다.</summary>
public sealed class ApplyRewriteLogTests
{
    // Scenario: PORTAL-004/S-41 로그 문구가 4.5절과 같다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-41")]
    [InlineData(20, "LDAP DLL의 적용 보고가 없어 같은 규칙을 새 일련번호로 다시 씁니다 (일련번호 9 → 10, 2/3)")]
    [InlineData(40, "규칙이 적용되지 않았습니다 (일련번호 11, 해시 d00000000000000B): 응답 없음 (같은 규칙을 4번 씀)")]
    public void CheckTimeout_NoReport_LogsSpecTextOnceWithoutDocumentContent(int elapsed, string line)
    {
        var rig = TrackerRig.WithPendingB();

        rig.Run(elapsed);

        Assert.Single(rig.Log.Warnings, line);
        Assert.DoesNotContain(rig.Log.All, text => text.Contains("DOC-B", StringComparison.Ordinal));
    }
}
