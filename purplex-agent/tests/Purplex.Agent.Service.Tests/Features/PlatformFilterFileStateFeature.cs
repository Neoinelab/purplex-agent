using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Service.Tests.Support.PlatformFilterTexts;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 깨졌거나 읽을 수 없는 파일, Windows의 거부, 일부만 만든 계획이 로그와 상태 사유로 드러나고 이전 필터는 그대로 남는다.</summary>
public sealed class PlatformFilterFileStateFeature : IDisposable
{
    private const uint AddRejected = 0x80320002;

    private readonly PlatformFilterRig _rig = new();

    public void Dispose() => _rig.Dispose();

    // Scenario: RPC-005/S-13 검증에 실패한 파일은 Windows를 건드리지 않고 이전 필터를 그대로 둔다
    [Fact]
    [Trait("Scenario", "RPC-005/S-13")]
    public async Task InvalidFileSaved_KeepsPreviousFiltersWithoutOpeningEngine()
    {
        // Given
        _rig.WithB3Installed().WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        var sessions = _rig.Engine.SessionsOpened;
        // When
        _rig.Save(PlatformFilterFiles.B3WithTcpProtocol());
        _rig.Settle();
        // Then
        Assert.Equal(sessions, _rig.Engine.SessionsOpened);
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.Contains(Invalid(PlatformFilterFiles.TcpError), _rig.Log.Warnings);
        Assert.Equal(ReasonInvalid(PlatformFilterFiles.TcpError), _rig.PlatformReason);
    }

    // Scenario: RPC-005/S-14 읽을 수 없는 파일은 Windows를 건드리지 않고 이전 필터를 그대로 둔다
    [Fact]
    [Trait("Scenario", "RPC-005/S-14")]
    public async Task LockedFile_KeepsPreviousFiltersWithoutOpeningEngine()
    {
        // Given
        _rig.WithB3Installed().WriteBytes(PlatformFilterRig.B3Bytes());
        using var lockHandle = new FileStream(_rig.FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
        // When
        await _rig.StartAsync();
        // Then
        Assert.Equal(0, _rig.Engine.SessionsOpened);
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.Contains(_rig.Log.Warnings, line => line.StartsWith(UnreadablePrefix, StringComparison.Ordinal));
        Assert.Equal(ReasonUnreadable, _rig.PlatformReason);
    }

    // Scenario: RPC-005/S-15 Windows가 필터 추가를 거부하면 트랜잭션을 취소해 이전 필터를 그대로 둔다
    [Fact]
    [Trait("Scenario", "RPC-005/S-15")]
    public async Task WindowsRejectsAddFilter_AbortsTransactionKeepsPreviousFiltersAndHostKeepsRunning()
    {
        // Given
        _rig.WithB3Installed().WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        var committedBefore = _rig.Engine.CommittedTransactions.Count;
        _rig.Engine.FailAt(PlatformFilterStep.AddFilter, AddRejected, occurrence: 2);
        // When
        _rig.Save(PlatformFilterFiles.EfsOnly);
        _rig.Settle();
        // Then
        Assert.False(_rig.Engine.Transactions[^1].Committed);
        Assert.Equal(committedBefore, _rig.Engine.CommittedTransactions.Count);
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.Contains(ApplyFailed("필터 추가", "0x80320002"), _rig.Log.Errors);
        Assert.Equal(ReasonApplyFailed("0x80320002"), _rig.PlatformReason);
        await _rig.StopAsync();
    }

    // Scenario: RPC-005/S-16 opnum 규칙을 빼고 적용하면 경고와 일부 적용 사유를 남긴다
    [Fact]
    [Trait("Scenario", "RPC-005/S-16")]
    public async Task Start_WindowsRejectsOpnum_AppliesRestWithWarningAndPartialReason()
    {
        // Given
        _rig.Engine.OpnumSupported = false;
        _rig.WriteFile(PlatformFilterFiles.OpnumMixed);
        // When
        await _rig.StartAsync();
        // Then
        Assert.Equal(2, _rig.Engine.OwnLines.Count(line => line.StartsWith("allow ", StringComparison.Ordinal) || line.StartsWith("block ", StringComparison.Ordinal)));
        Assert.Equal(2, _rig.Engine.OwnLines.Count(line => line.StartsWith("audit ", StringComparison.Ordinal)));
        Assert.Contains(OpnumSkipped("DCSync 차단"), _rig.Log.Warnings);
        Assert.Contains(Applied(3, 2, 2, _rig.HashOf(PlatformFilterFiles.OpnumMixed)), _rig.Log.Infos);
        Assert.Equal(ReasonPartial(1, "DCSync 차단"), _rig.PlatformReason);
    }

    // Scenario: RPC-005/S-17 깨진 파일을 고쳐 적용에 성공하면 상태 사유가 꺼진다
    [Fact]
    [Trait("Scenario", "RPC-005/S-17")]
    public async Task InvalidReasonOn_FixedFileApplied_ReasonOffAndOtherReasonsUntouched()
    {
        // Given
        _rig.WriteFile(PlatformFilterFiles.B3WithTcpProtocol());
        await _rig.StartAsync();
        Assert.Equal(ReasonInvalid(PlatformFilterFiles.TcpError), _rig.PlatformReason);
        _rig.Reasons.Set(StatusReasonSlot.Injection, "DLL not injected into LSASS: 시험");
        _rig.Reasons.Set(StatusReasonSlot.RulesNotApplied, "LDAP rules not applied by hook: 시험");
        _rig.Reasons.Set(StatusReasonSlot.RpcRulesNotApplied, "RPC rules not applied by hook: 시험");
        // When
        _rig.SaveB3();
        _rig.Settle();
        // Then
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
        Assert.Null(_rig.PlatformReason);
        Assert.Equal("DLL not injected into LSASS: 시험", _rig.Reasons.Get(StatusReasonSlot.Injection));
        Assert.Equal("LDAP rules not applied by hook: 시험", _rig.Reasons.Get(StatusReasonSlot.RulesNotApplied));
        Assert.Equal("RPC rules not applied by hook: 시험", _rig.Reasons.Get(StatusReasonSlot.RpcRulesNotApplied));
    }

    // Scenario: RPC-005/S-17 깨진 파일을 고쳐 적용에 성공하면 상태 사유가 꺼진다
    [Fact]
    [Trait("Scenario", "RPC-005/S-17")]
    public void PlatformFiltersSlot_SitsRightAfterRpcRulesNotApplied()
    {
        // Given
        // When
        // Then
        Assert.Equal(StatusReasonSlot.RpcRulesNotApplied + 1, StatusReasonSlot.PlatformFilters);
        Assert.True(StatusReasonSlot.PlatformFilters < StatusReasonSlot.RpcInjectionStatusUnknown);
    }

    // Scenario: RPC-005/S-18 만들지 않은 규칙이 다섯 개를 넘으면 사유에는 다섯 개만 적고 나머지 수를 붙인다
    [Fact]
    [Trait("Scenario", "RPC-005/S-18")]
    public async Task SixSkippedRules_ReasonListsFivePlusRemainderAndWarnsPerRule()
    {
        // Given
        _rig.Engine.OpnumSupported = false;
        _rig.WriteFile(PlatformFilterFiles.SixOpnumRulesAndEfs());
        // When
        await _rig.StartAsync();
        // Then
        Assert.Equal(ReasonPartial(6, "r1, r2, r3, r4, r5 (+1 more)"), _rig.PlatformReason);
        var skipWarnings = _rig.Log.Warnings.Where(line => line.StartsWith("Windows가 opnum 조건을 받지 않아", StringComparison.Ordinal));
        Assert.Equal(Enumerable.Range(1, 6).Select(number => OpnumSkipped("r" + number)), skipWarnings);
    }
}
