using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Infrastructure.PlatformFilters;

namespace Purplex.Agent.Integration.Tests.PlatformFilters;

/// <summary>
/// 실제 Windows 필터 엔진을 동적 세션으로만 쓰는 시험(RPC-005 BR-51, BR-52). 관리자 권한이 필요하고 platformFilters.enabled가 true일 때만 돈다.
/// 계약(Infrastructure.PlatformFilters): <c>WindowsFilterSession.OpenDynamic()</c>이 세션을 열고(닫으면 객체가 모두 사라짐),
/// <c>session.CreateEngine(PlatformFilterIdentity)</c>가 그 세션 위에서 공급자·하위 계층 GUID만 다른 <see cref="IPlatformFilterEngine"/>을 만든다.
/// </summary>
public sealed class PlatformFilterApplyIntegrationTests
{
    // Scenario: RPC-005/S-40 계획을 한 트랜잭션으로 적용하면 공급자·하위 계층·필터가 함께 생긴다
    [Fact]
    [Trait("Scenario", "RPC-005/S-40")]
    public void Apply_BasicPlan_CreatesProviderSublayerAndFiltersWithoutPersistentMarks()
    {
        // Given
        var uuid = PlatformFilterSupport.UnusedUuid();
        var plan = PlatformFilterSupport.BasicPlan(uuid);
        using var session = WindowsFilterSession.OpenDynamic();
        var identity = PlatformFilterSupport.NewIdentity();
        var engine = session.CreateEngine(identity);
        // When
        var applied = engine.Apply(plan);
        // Then
        Assert.True(applied.Succeeded, applied.Failure?.ToString());
        var snapshot = engine.ReadOwn().Value!;
        AssertSameFilters(plan.Decisions, snapshot.Decisions);
        AssertSameFilters(plan.Audits, snapshot.Audits);
        Assert.True(session.ProviderExists(identity.ProviderKey));
        Assert.True(session.SublayerExists(identity.SublayerKey));
        Assert.False(session.HasPersistentObjects(identity));
        // 필터마다 어댑터가 실제로 쓴 공급자가 시험 공급자 GUID인지 본다(S-09의 공급자 확인이 가리키는 값).
        Assert.All(snapshot.Decisions.Concat(snapshot.Audits), filter => Assert.Equal(identity.ProviderKey, session.ProviderOfFilter(filter.Key)));
    }

    // Scenario: RPC-005/S-41 다시 적용하면 이전 우리 필터는 모두 바뀌고 다른 공급자의 필터는 그대로다
    [Fact]
    [Trait("Scenario", "RPC-005/S-41")]
    public void Apply_Again_ReplacesOurFiltersAndLeavesOtherProviderUntouched()
    {
        // Given
        var uuid = PlatformFilterSupport.UnusedUuid();
        using var session = WindowsFilterSession.OpenDynamic();
        var ours = session.CreateEngine(PlatformFilterSupport.NewIdentity());
        var other = session.CreateEngine(PlatformFilterSupport.NewIdentity());
        Assert.True(ours.Apply(PlatformFilterSupport.BasicPlan(uuid)).Succeeded);
        Assert.True(other.Apply(PlatformFilterSupport.BasicPlan(uuid)).Succeeded);
        var otherBefore = other.ReadOwn().Value!;
        var replacement = PlatformFilterSupport.Plan(("t-np", "block", true, "{\"uuid\":\"" + uuid + "\",\"protocol\":\"ncacn_np\"}"));
        // When
        var applied = ours.Apply(new PlatformFilterPlan(replacement.Decisions, [], []));
        // Then
        Assert.True(applied.Succeeded, applied.Failure?.ToString());
        var snapshot = ours.ReadOwn().Value!;
        Assert.Equal([$"block 1 uuid={uuid} protocol=ncacn_np | t-np"], PlatformFilterListing.Lines(snapshot).Skip(1));
        var otherAfter = other.ReadOwn().Value!;
        Assert.Equal(otherBefore.Decisions.Select(filter => filter.Key), otherAfter.Decisions.Select(filter => filter.Key));
        Assert.Equal(PlatformFilterListing.Lines(otherBefore), PlatformFilterListing.Lines(otherAfter));
    }

    // Scenario: RPC-005/S-42 트랜잭션 도중 Windows가 필터를 거부하면 이전 필터가 그대로 남는다
    [Fact]
    [Trait("Scenario", "RPC-005/S-42")]
    public void Apply_WindowsRejectsOneFilter_LeavesPreviousFiltersExactlyAsBefore()
    {
        // Given
        var uuid = PlatformFilterSupport.UnusedUuid();
        var plan = PlatformFilterSupport.BasicPlan(uuid);
        using var session = WindowsFilterSession.OpenDynamic();
        var identity = PlatformFilterSupport.NewIdentity();
        var engine = session.CreateEngine(identity);
        Assert.True(engine.Apply(plan).Succeeded);
        var before = engine.ReadOwn().Value!;
        var broken = session.CreateEngineWithBrokenLastFilter(identity);
        var mixed = new PlatformFilterPlan([plan.Decisions[0], plan.Decisions[1], plan.Decisions[0]], [], []);
        // When
        var result = broken.Apply(mixed);
        // Then
        Assert.False(result.Succeeded);
        Assert.Equal(PlatformFilterStep.AddFilter, result.Failure!.Value.Step);
        Assert.NotEqual(0u, result.Failure.Value.ErrorCode);
        var after = engine.ReadOwn().Value!;
        Assert.Equal(before.Decisions.Select(filter => filter.Key), after.Decisions.Select(filter => filter.Key));
        Assert.Equal(before.Audits.Select(filter => filter.Key), after.Audits.Select(filter => filter.Key));
        Assert.Equal(3, after.Decisions.Count + after.Audits.Count);
    }

    // Scenario: RPC-005/S-43 모두 지우기는 시험 공급자의 객체만 지운다
    [Fact]
    [Trait("Scenario", "RPC-005/S-43")]
    public void RemoveAll_RemovesOnlyTestProviderObjectsAndReportsCounts()
    {
        // Given
        var uuid = PlatformFilterSupport.UnusedUuid();
        using var session = WindowsFilterSession.OpenDynamic();
        var identity = PlatformFilterSupport.NewIdentity();
        var otherIdentity = PlatformFilterSupport.NewIdentity();
        var ours = session.CreateEngine(identity);
        var other = session.CreateEngine(otherIdentity);
        Assert.True(ours.Apply(PlatformFilterSupport.BasicPlan(uuid)).Succeeded);
        Assert.True(other.Apply(PlatformFilterSupport.BasicPlan(uuid)).Succeeded);
        var otherBefore = PlatformFilterListing.Lines(other.ReadOwn().Value!);
        // When
        var removal = ours.RemoveAll();
        // Then
        Assert.True(removal.Succeeded, removal.Failure?.ToString());
        Assert.Equal(new EngineCounts(2, 1), removal.Value!.Counts);
        Assert.True(removal.Value.SublayerRemoved);
        Assert.True(removal.Value.ProviderRemoved);
        var snapshot = ours.ReadOwn().Value!;
        Assert.False(snapshot.ProviderExists);
        Assert.False(snapshot.SublayerExists);
        Assert.Empty(snapshot.Decisions);
        Assert.Empty(snapshot.Audits);
        Assert.False(session.ProviderExists(identity.ProviderKey));
        Assert.True(session.ProviderExists(otherIdentity.ProviderKey));
        Assert.Equal(otherBefore, PlatformFilterListing.Lines(other.ReadOwn().Value!));
    }

    private static void AssertSameFilters(IReadOnlyList<PlannedFilter> expected, IReadOnlyList<EngineFilter> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var index = 0; index < expected.Count; index++)
        {
            Assert.Equal(expected[index].Weight, actual[index].Weight);
            Assert.Equal(expected[index].Action, actual[index].Action);
            Assert.Equal(expected[index].DisplayName, actual[index].DisplayName);
            Assert.Equal(
                expected[index].Conditions.OrderBy(condition => condition.Field),
                actual[index].Conditions.OrderBy(condition => condition.Field));
        }
    }
}
