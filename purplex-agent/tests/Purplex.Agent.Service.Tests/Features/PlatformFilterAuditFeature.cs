using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Service.Tests.Support.PlatformFilterTexts;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 감사 정책 RPC Events를 읽기만 하고, 기록 필터가 있는데 꺼져 있으면 경고한다. 적용 결과는 정책 읽기에 영향받지 않는다.</summary>
public sealed class PlatformFilterAuditFeature : IDisposable
{
    private readonly PlatformFilterRig _rig = new();

    public void Dispose() => _rig.Dispose();

    // Scenario: RPC-005/S-30 기록 필터가 있는데 RPC Events 감사가 꺼져 있으면 경고만 남긴다
    [Fact]
    [Trait("Scenario", "RPC-005/S-30")]
    public async Task AuditFiltersAndPolicyOff_WarnsOnceReadsOnceAndNeverWrites()
    {
        // Given
        _rig.Audit.SuccessEnabled = false;
        _rig.Audit.FailureEnabled = false;
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        // When
        await _rig.StartAsync();
        // Then
        Assert.Single(_rig.Log.Warnings, line => line == AuditOff);
        Assert.Equal(1, _rig.Audit.Reads);
        Assert.Equal(0, _rig.Audit.Writes);
        Assert.Single(typeof(IAuditPolicyReader).GetMethods());
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.Null(_rig.PlatformReason);
    }

    // Scenario: RPC-005/S-31 기록 필터가 없으면 감사 정책을 읽지 않는다
    [Fact]
    [Trait("Scenario", "RPC-005/S-31")]
    public async Task NoAuditFilters_NeverReadsAuditPolicy()
    {
        // Given
        _rig.Audit.SuccessEnabled = false;
        _rig.Audit.FailureEnabled = false;
        _rig.WriteFile(PlatformFilterFiles.NoAudit);
        // When
        await _rig.StartAsync();
        // Then
        Assert.Equal(0, _rig.Audit.Reads);
        Assert.Equal(0, _rig.Audit.Writes);
        Assert.DoesNotContain(AuditOff, _rig.Log.Warnings);
    }

    // Scenario: RPC-005/S-32 감사 정책을 읽지 못해도 적용 결과는 그대로다
    [Fact]
    [Trait("Scenario", "RPC-005/S-32")]
    public async Task AuditPolicyUnreadable_LogsInfoAndKeepsApplyResult()
    {
        // Given
        _rig.Audit.ReadFailureCode = 0x00000522;
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        // When
        await _rig.StartAsync();
        // Then
        Assert.Contains(AuditUnreadable("0x00000522"), _rig.Log.Infos);
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.Null(_rig.PlatformReason);
    }
}
