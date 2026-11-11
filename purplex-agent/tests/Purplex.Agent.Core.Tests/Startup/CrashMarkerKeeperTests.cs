using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// 크래시 반복 방지(BR-42~50)의 계약. 표시 판단은 <c>CrashMarkerKeeper</c>가 하고 주기 처리가 <c>Tick()</c>을 부른다.
/// 키퍼의 입구: <c>OnProtectionAdded()</c>, <c>OnProtectionRemoved()</c>, <c>BeginReconnect()</c>, <c>Tick()</c>.
/// 표시 해석은 <c>CrashMarkerFormat</c>(Core.Startup)가 바이트에서 하고, 손상 판정은 BR-43을 따른다.
/// </summary>
public sealed class CrashMarkerKeeperTests
{
    private const string P = @"C:\ProgramData\PurpleXAgent\ldap-start-marker.json";
    private static readonly TimeSpan Stable = TimeSpan.FromMinutes(10);

    private static void InjectOnce(PathRig rig) => rig.Drive(rig.NewPath.InjectAsync(rig.Request, CancellationToken.None));

    // Scenario: LDAP-002/S-44 표시는 서비스 시작 한 번에 한 번만 늘린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-44")]
    public void InjectAsync_ThreeAttemptsFailTwiceThenSucceed_WritesMarkerValueOnlyOnce()
    {
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt(
            AttemptResult.Failure("대상 열기", 5), AttemptResult.Failure("대상 열기", 5), AttemptResult.Success));

        InjectOnce(rig);

        Assert.Equal(3, rig.Attempt.Calls);
        Assert.Equal([1], rig.Marker.Writes);
    }

    // Scenario: LDAP-002/S-45 표시가 손상이거나 쓰지 못하면 주입하지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-45")]
    [InlineData("JSON이 깨짐", "크래시 방지 표시 파일이 손상되었습니다 (" + P + ")")]
    [InlineData("schemaVersion이 2", "크래시 방지 표시 파일이 손상되었습니다 (" + P + ")")]
    [InlineData("consecutiveStarts가 0", "크래시 방지 표시 파일이 손상되었습니다 (" + P + ")")]
    [InlineData("쓰기가 이유 R로 실패", "크래시 방지 표시를 쓰지 못했습니다 (쓰기 실패 이유 R)")]
    public void InjectAsync_MarkerCorruptOrUnwritable_DoesNotInjectAndSetsReason(string state, string reason)
    {
        var marker = new FakeCrashMarkerFile();
        switch (state)
        {
            case "JSON이 깨짐":
                marker.SetRaw("{\"schemaVersion\":1,\"consecutiveSt");
                break;
            case "schemaVersion이 2":
                marker.SetRaw("{\"schemaVersion\":2,\"consecutiveStarts\":1,\"lastStartAt\":\"2026-11-09T01:02:03.123Z\"}");
                break;
            case "consecutiveStarts가 0":
                marker.SetRaw("{\"schemaVersion\":1,\"consecutiveStarts\":0,\"lastStartAt\":\"2026-11-09T01:02:03.123Z\"}");
                break;
            default:
                marker.WriteFailure = "쓰기 실패 이유 R";
                break;
        }

        var rig = new PathRig(marker, new FakeInjectionAttempt());

        InjectOnce(rig);

        Assert.Equal(0, rig.Attempt.Calls);
        Assert.Equal(PathRig.InjectionPrefix + reason, rig.InjectionReason);
    }

    // Scenario: LDAP-002/S-46 소유자가 다른 표시는 무시하고 새로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-46")]
    public void InjectAsync_MarkerOwnedByOrdinaryUser_IgnoresItWritesOneAndInjects()
    {
        var marker = FakeCrashMarkerFile.WithValue(3);
        marker.OwnerAllowed = false;
        var rig = new PathRig(marker, new FakeInjectionAttempt());

        InjectOnce(rig);

        Assert.Contains($"크래시 방지 표시 파일의 소유자가 허용되지 않아 무시합니다 ({P})", rig.Log.Warnings);
        Assert.Equal([1], marker.Writes);
        Assert.Equal(1, rig.Attempt.Calls);
    }

    // Scenario: LDAP-002/S-47 첫 protection_added 뒤 10분이 지나면 표시를 지운다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-47")]
    public void Tick_TenMinutesAfterFirstProtectionAdded_DeletesMarker()
    {
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());
        InjectOnce(rig);
        Assert.Equal(1, rig.Marker.Value);

        rig.Keeper.OnProtectionAdded();
        rig.Clock.Advance(Stable);
        rig.Keeper.Tick();

        Assert.Null(rig.Marker.Value);
        Assert.Equal(1, rig.Marker.DeleteCalls);
    }

    // Scenario: LDAP-002/S-48 10분 전에 protection_removed가 오면 재기를 멈춘다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-48")]
    public void Tick_ProtectionRemovedBeforeTenMinutes_KeepsMarker()
    {
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());
        InjectOnce(rig);
        rig.Keeper.OnProtectionAdded();
        rig.Clock.Advance(TimeSpan.FromMinutes(5));

        rig.Keeper.OnProtectionRemoved();
        rig.Clock.Advance(Stable);
        rig.Keeper.Tick();

        Assert.Equal(1, rig.Marker.Value);
        Assert.Equal(0, rig.Marker.DeleteCalls);
    }

    // Scenario: LDAP-002/S-48 10분 전에 protection_removed가 오면 재기를 멈춘다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-48")]
    public void Tick_ProtectionAddedAgainAfterRemoval_CountsTenMinutesFromTheSecondOne()
    {
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt());
        InjectOnce(rig);
        rig.Keeper.OnProtectionAdded();
        rig.Clock.Advance(TimeSpan.FromMinutes(5));
        rig.Keeper.OnProtectionRemoved();
        rig.Keeper.OnProtectionAdded();

        rig.Clock.Advance(TimeSpan.FromMinutes(9));
        rig.Keeper.Tick();
        Assert.Equal(1, rig.Marker.Value);
        rig.Clock.Advance(TimeSpan.FromMinutes(1));
        rig.Keeper.Tick();

        Assert.Null(rig.Marker.Value);
    }

    // Scenario: LDAP-002/S-49 표시를 지우지 못하면 경고 한 번과 60초 재시도이다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-49")]
    public void Tick_DeleteFailsTwice_WarnsOnceRetriesEvery60SecondsAndKeepsReasonsClear()
    {
        var marker = FakeCrashMarkerFile.WithValue(1);
        marker.DeleteFailuresLeft = 2;
        var rig = new PathRig(marker, new FakeInjectionAttempt());
        rig.Keeper.OnProtectionAdded();
        rig.Clock.Advance(Stable);

        rig.Keeper.Tick();
        rig.Clock.Advance(TimeSpan.FromSeconds(60));
        rig.Keeper.Tick();
        rig.Clock.Advance(TimeSpan.FromSeconds(60));
        rig.Keeper.Tick();

        var warnings = rig.Log.Warnings.Where(line => line.StartsWith("크래시 방지 표시 파일을 지우지 못했습니다: ", StringComparison.Ordinal));
        Assert.Equal(["크래시 방지 표시 파일을 지우지 못했습니다: 지우기 실패 흉내"], warnings);
        Assert.Equal(3, marker.DeleteCalls);
        Assert.Null(marker.Value);
        Assert.Empty(rig.Reasons.Current);
    }

    // Scenario: LDAP-002/S-50 확실히 실패한 주입만 표시를 되돌린다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-50")]
    [InlineData(null, "대상 열기,대상 열기,대상 열기", null)]
    [InlineData(2, "모듈 확인,모듈 확인,모듈 확인", 2)]
    [InlineData(null, "대상 열기,스레드 대기,대상 열기", 1)]
    [InlineData(null, "대상 열기,8단계 읽기,대상 열기", 1)]
    [InlineData(null, "대상 열기,시도 첫 단계 읽기,대상 열기", null)]
    public void InjectAsync_ThreeFailures_RevertsMarkerOnlyWhenAllFailuresAreCertain(int? before, string steps, int? after)
    {
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(before), FakeInjectionAttempt.FailingAt(steps.Split(',')));

        InjectOnce(rig);

        Assert.Equal(3, rig.Attempt.Calls);
        Assert.Equal(after, rig.Marker.Value);
    }

    // Scenario: LDAP-002/S-51 재연결 경로는 표시 값을 늘리지 않고 10분 뒤 지운다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-51")]
    public void Tick_ReconnectPath_DoesNotWriteAndDeletesMarkerAfterTenMinutes()
    {
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(2), new FakeInjectionAttempt());
        var reconnect = rig.Reconnect.RunAsync(CancellationToken.None);

        rig.Waiter.OnConnectionChanged(true);
        rig.Drive(reconnect);
        rig.Clock.Advance(Stable);
        rig.Keeper.Tick();

        Assert.Empty(rig.Marker.Writes);
        Assert.Null(rig.Marker.Value);
    }
}
