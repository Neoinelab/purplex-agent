using Purplex.Agent.Core.Applying;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: RPC 시작 경로는 한 단계가 실패해도 통로를 열어 둔다(RPC-004 BR-10, BR-12, BR-13).
/// 규칙 문서는 규칙 처리 Fake의 글자로 정한다: "SYNTAX"로 시작하면 문법 오류, 그 밖은 정상.
/// </summary>
public sealed class RpcStartFailureFeature
{
    private const string FileRejected = "RPC 시작 때 규칙 파일을 거부했습니다: ";
    private const string BackupRejected = "RPC 시작 때 .bak 파일을 거부했습니다: ";

    // Scenario: RPC-004/S-12 감시를 시작하지 못해도 경고만 남기고 나머지 단계를 한다
    [Fact]
    [Trait("Scenario", "RPC-004/S-12")]
    public async Task Start_WatchFails_WarnsAndContinuesOtherSteps()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.RpcWatch.Failure = "접근이 거부되었습니다";
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Single(rig.Log.Warnings, "RPC 규칙 파일 감시를 시작하지 못했습니다: 접근이 거부되었습니다");
        Assert.Equal(1, rig.RpcWriter.Calls);
        Assert.Equal(1, rig.RpcPipe.Starts);
        Assert.Equal(1, rig.Order.CountOf("RPC 주기 처리 시작"));
        Assert.DoesNotContain(rig.Log.All, line => line.StartsWith("RPC 보호 시작 중 오류가 났습니다", StringComparison.Ordinal));
    }

    // Scenario: RPC-004/S-13 시작 때 규칙 거부 경고는 RPC 앞머리를 단다
    [Fact]
    [Trait("Scenario", "RPC-004/S-13")]
    public async Task Start_RulesFileSyntaxErrorBackupGood_WarnsOnceWithRpcPrefixAndBackupReason()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        StartPathRig.WriteFile(rig.RpcRulesPath, "SYNTAX-file");
        StartPathRig.WriteFile(rig.RpcRulesPath + ".bak", "GOOD-bak");
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Single(StartWarnings(rig), line => line.StartsWith(FileRejected, StringComparison.Ordinal));
        Assert.Single(StartWarnings(rig));
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("시작 때 ", StringComparison.Ordinal));
        Assert.Equal("RPC rules file invalid: .bak 규칙으로 시작했습니다", rig.Reason(StatusReasonSlot.RpcRulesFileInvalid));
    }

    // Scenario: RPC-004/S-13 시작 때 규칙 거부 경고는 RPC 앞머리를 단다
    [Fact]
    [Trait("Scenario", "RPC-004/S-13")]
    public async Task Start_RulesFileUnreadable_WarnsReadFailureAndStartsWithEmptyRules()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.RpcReadFailure = "잠김";
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Equal(["RPC 시작 때 규칙 파일을 읽지 못했습니다: 잠김"], StartWarnings(rig));
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("시작 때 ", StringComparison.Ordinal));
        Assert.Equal("RPC rules file invalid: 빈 규칙으로 시작했습니다", rig.Reason(StatusReasonSlot.RpcRulesFileInvalid));
    }

    // Scenario: RPC-004/S-13 시작 때 규칙 거부 경고는 RPC 앞머리를 단다
    [Fact]
    [Trait("Scenario", "RPC-004/S-13")]
    public async Task Start_RulesFileAndBackupBothRejected_WarnsOneLineForEachWithRpcPrefix()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        StartPathRig.WriteFile(rig.RpcRulesPath, "SYNTAX-file");
        StartPathRig.WriteFile(rig.RpcRulesPath + ".bak", "SYNTAX-bak");
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        var warnings = StartWarnings(rig);
        Assert.Equal(2, warnings.Count);
        Assert.Single(warnings, line => line.StartsWith(FileRejected, StringComparison.Ordinal));
        Assert.Single(warnings, line => line.StartsWith(BackupRejected, StringComparison.Ordinal));
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("시작 때 ", StringComparison.Ordinal));
        Assert.Equal("RPC rules file invalid: 빈 규칙으로 시작했습니다", rig.Reason(StatusReasonSlot.RpcRulesFileInvalid));
    }

    // Scenario: RPC-004/S-14 빈 규칙 문서를 만들지 못해도 파이프와 주기 처리는 시작한다
    [Fact]
    [Trait("Scenario", "RPC-004/S-14")]
    public async Task Start_EmptyDocumentCannotBeBuilt_LogsErrorAndStillStartsPipeAndPeriodicWork()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.Rules.EmptyDocumentFailure = "규칙 라이브러리 없음";
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Single(rig.Log.Errors, "RPC 빈 규칙 문서를 만들지 못했습니다: 규칙 라이브러리 없음");
        Assert.Equal(0, rig.RpcWriter.Calls);
        Assert.Equal("RPC rules not applied by hook: 빈 규칙 문서를 만들지 못했습니다", rig.Reason(StatusReasonSlot.RpcRulesNotApplied));
        Assert.Equal(1, rig.RpcPipe.Starts);
        Assert.Equal(1, rig.Order.CountOf("RPC 주기 처리 시작"));
    }

    // Scenario: RPC-004/S-15 첫 문서 쓰기에 실패해도 파이프와 주기 처리는 시작한다
    [Fact]
    [Trait("Scenario", "RPC-004/S-15")]
    public async Task Start_FirstWriteFails_SetsReasonAndStillStartsPipeAndPeriodicWork()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-A");
        rig.RpcWriter.FailNext(@"객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)");
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        Assert.Equal(
            @"RPC rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)",
            rig.Reason(StatusReasonSlot.RpcRulesNotApplied));
        Assert.Equal(1, rig.RpcPipe.Starts);
        Assert.Equal(1, rig.Order.CountOf("RPC 주기 처리 시작"));
    }

    // Scenario: RPC-004/S-16 기준 바이트는 규칙 파일로 시작해 쓰기에 성공했을 때만 정해진다
    [Fact]
    [Trait("Scenario", "RPC-004/S-16")]
    public async Task Change_StartedFromRulesFileAndWriteSucceeded_SameBytesAreNotWrittenAgain()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-A");
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        // When
        rig.RpcWatch.Notify();
        rig.Tick(600);
        Thread.Sleep(300);
        // Then
        Assert.Equal(1, rig.RpcWriter.Calls);
    }

    // Scenario: RPC-004/S-16 기준 바이트는 규칙 파일로 시작해 쓰기에 성공했을 때만 정해진다
    [Fact]
    [Trait("Scenario", "RPC-004/S-16")]
    public async Task Change_StartedWriteFailed_SameBytesAreWrittenAgain()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-A");
        rig.RpcWriter.FailNext("쓰기 실패 흉내");
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        // When
        rig.RpcWatch.Notify();
        rig.Tick(600);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWriter.Calls == 2));
    }

    // Scenario: RPC-004/S-16 기준 바이트는 규칙 파일로 시작해 쓰기에 성공했을 때만 정해진다
    [Fact]
    [Trait("Scenario", "RPC-004/S-16")]
    public async Task Change_StartedFromBackup_CopyingBackupToRulesFileWritesNextSequenceAndClearsReason()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        StartPathRig.WriteFile(rig.RpcRulesPath, "SYNTAX-file");
        StartPathRig.WriteFile(rig.RpcRulesPath + ".bak", "GOOD-bak");
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        File.Copy(rig.RpcRulesPath + ".bak", rig.RpcRulesPath, overwrite: true);
        // When
        rig.RpcWatch.Notify();
        rig.Tick(600);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWriter.Documents.Count == 2));
        Assert.Equal(rig.RpcWriter.Documents[0].Sequence + 1, rig.RpcWriter.Documents[1].Sequence);
        Assert.True(StartPathRig.WaitUntil(() => rig.Reason(StatusReasonSlot.RpcRulesFileInvalid) is null));
    }

    private static List<string> StartWarnings(StartPathRig rig) =>
        rig.Log.Warnings.Where(line => line.Contains("시작 때", StringComparison.Ordinal)).ToList();
}
