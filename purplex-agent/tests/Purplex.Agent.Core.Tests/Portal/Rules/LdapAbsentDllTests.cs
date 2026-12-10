using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// DLL이 지금 LSASS에 있는지 알 수 없는 상황을 조회가 "적용됨"으로 답하지 않는다(PORTAL-004 BR-23·BR-24, BR-27의 2a줄).
/// 계약(Core.Portal.Rules): <c>LdapRuleUpdated.Judge(bool appliedByDll, LdapApplySnapshot apply)</c>.
/// 시작 경로 오류는 LDAP용 <c>StartPathFailureReporter</c>가 <c>PathServices.Journal</c>에 적는다.
/// </summary>
public sealed class LdapAbsentDllTests
{
    // Scenario: PORTAL-004/S-48 LDAP ruleUpdated는 DLL이 연결돼 있지 않으면 거짓이고 가짜 항목을 만들지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-48")]
    [InlineData(true, false, "false")]
    [InlineData(true, true, "true")]
    [InlineData(false, true, "false")]
    public void Pulled_HistoryAndConnection_DecidesRuleUpdatedWithoutItems(bool appliedByDll, bool connected, string expected)
    {
        var rig = new TrackerRig(firstSequence: 8, connected);
        var apply = rig.Tracker.Snapshot;
        var file = PortalSamples.Utf8("""{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[]}""");

        var response = RuleResponses.Pulled(new RulePullInput(file, rig.Clock.GetUtcNow(), null, LdapRuleUpdated.Judge(appliedByDll, apply))
        {
            NotInjected = LsassNotAppliedItems.Build(new LsassInjectionJournal(rig.Clock).Latest, apply),
        });

        Assert.EndsWith("\"notInjectedReason\":[]}", response.Payload, StringComparison.Ordinal);
        using var payload = System.Text.Json.JsonDocument.Parse(response.Payload);
        Assert.Equal(expected == "true", payload.RootElement.GetProperty("ruleUpdated").GetBoolean());
        Assert.Equal(expected == "true" ? string.Empty : "waiting: DLL의 적용 보고를 기다립니다", payload.RootElement.GetProperty("message").GetString());
    }

    // Scenario: PORTAL-004/S-50 LDAP 시작 경로가 예외로 끝나면 DLL 연결이 없을 때 fail 항목이 된다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-50")]
    [InlineData("주입을 정하기 전", 0, null)]
    [InlineData("주입 시도 중", 1, 1234L)]
    public void Build_StartPathThrewWithoutConnection_IsFailItemWithExceptionType(string moment, int attempts, long? processId)
    {
        var rig = new TrackerRig(firstSequence: 8, connected: false);
        var path = NewPathRig();
        if (moment == "주입 시도 중")
        {
            path.Journal.Target(1234);
            path.Journal.AttemptStarted();
        }

        Throw(path, StartPathFailureProfile.Ldap);
        var items = LsassNotAppliedItems.Build(path.Journal.Latest, rig.Tracker.Snapshot);

        var item = Assert.Single(items);
        Assert.Equal(("ldap", "lsass.exe", processId), (item.Protection, item.ProcessName, item.ProcessId));
        Assert.Equal(("fail", attempts, "시작 경로 오류 (InvalidOperationException)"), (item.Reason, item.Attempts, item.Detail));
    }

    // Scenario: PORTAL-004/S-50 LDAP 시작 경로가 예외로 끝나면 DLL 연결이 없을 때 fail 항목이 된다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-50")]
    [InlineData("LDAP", true)]
    [InlineData("RPC", false)]
    public void Build_ConnectedDllOrRpcStartPathError_HasNoItem(string failedPath, bool connected)
    {
        var rig = new TrackerRig(firstSequence: 8, connected);
        var path = NewPathRig();

        Throw(path, failedPath == "LDAP" ? StartPathFailureProfile.Ldap : StartPathFailureProfile.Rpc);
        var items = LsassNotAppliedItems.Build(path.Journal.Latest, rig.Tracker.Snapshot);

        Assert.Empty(items);
    }

    private static PathRig NewPathRig() => new(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());

    private static void Throw(PathRig path, StartPathFailureProfile profile) =>
        new StartPathFailureReporter(path.Services, profile).Report(new InvalidOperationException("비밀 경로"));
}
