using System.Text;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Tests.Applying;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// DLL의 해제 사유 글자로 time_over와 fail을 가른다(PORTAL-004 BR-51).
/// 계약(Core.Portal.Rules): <c>DllReleaseReason.Classify(string reason)</c>가 <c>"time_over"</c> 또는 <c>"fail"</c>을 돌려준다.
/// </summary>
public sealed class DllReleaseReasonTests
{
    // Scenario: PORTAL-004/S-39 정확히 세 글자만 time_over이다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-39")]
    [InlineData("첫 후킹 설정 문서 대기 시간 초과 (10초)", "time_over")]
    [InlineData("첫 후킹 설정 문서 대기 시간 초과 (25초)", "time_over")]
    [InlineData("첫 후킹 설정 문서 대기 시간 초과", "fail")]
    [InlineData("첫 RPC 규칙 문서 대기 시간 초과 (25초)", "time_over")]
    [InlineData("첫 RPC 규칙 문서 대기 시간 초과", "fail")]
    [InlineData("첫 rpc 규칙 문서 대기 시간 초과 (25초)", "fail")]
    [InlineData("규칙 DLL을 준비하지 못했습니다", "fail")]
    [InlineData("후킹할 RPC 진입점이 없습니다", "fail")]
    [InlineData("DLL 작업 오류", "fail")]
    public void Classify_ReleaseReason_IsTimeOverOnlyForTheThreeExactTexts(string reason, string value) =>
        Assert.Equal(value, DllReleaseReason.Classify(reason));

    // Scenario: PORTAL-004/S-39 정확히 세 글자만 time_over이다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-39")]
    [InlineData("첫 후킹 설정 문서 대기 시간 초과 (10초)", true, "time_over", 1)]
    [InlineData("첫 후킹 설정 문서 대기 시간 초과 (25초)", true, "time_over", 1)]
    [InlineData("규칙 DLL을 준비하지 못했습니다", true, "fail", 1)]
    [InlineData("DLL 작업 오류", false, "fail", 0)]
    public void Build_LsassDllReleased_UsesTheClassifiedReasonAndCountsInjections(
        string reason, bool injectedNow, string value, int attempts)
    {
        var path = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());
        if (injectedNow)
        {
            path.Drive(path.NewPath.InjectAsync(path.Request, CancellationToken.None));
        }

        path.Waiter.OnProtectionRemoved(reason);

        var item = Assert.Single(LsassNotAppliedItems.Build(path.Journal.Latest, new TrackerRig(1).Tracker.Snapshot));

        Assert.Equal((value, attempts, $"DLL이 보호를 해제했습니다 ({reason})"), (item.Reason, item.Attempts, item.Detail));
    }

    // Scenario: PORTAL-004/S-40 해제 사유 예시 파일을 네이티브와 에이전트가 함께 읽는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-40")]
    [InlineData("ldap-event", "첫 후킹 설정 문서 대기 시간 초과 (10초)")]
    [InlineData("rpc-event", "첫 RPC 규칙 문서 대기 시간 초과 (25초)")]
    public void Classify_ReasonReadFromSharedSampleLine_IsTimeOver(string folder, string expected)
    {
        var line = Encoding.UTF8.GetBytes(ContractSamples.ReadText($"{folder}/protection-removed-timeout.jsonl"));
        var log = new ListAgentLog();
        string reason;
        if (folder == "ldap-event")
        {
            Assert.True(new LdapEventLineReader(log).TryRead(line, out var ldap));
            reason = ldap!.Reason;
        }
        else
        {
            Assert.True(new RpcEventLineReader(log).TryRead(line, out var rpc));
            reason = rpc!.Reason;
        }

        var value = DllReleaseReason.Classify(reason);

        Assert.Equal(expected, reason);
        Assert.Equal("time_over", value);
    }
}
