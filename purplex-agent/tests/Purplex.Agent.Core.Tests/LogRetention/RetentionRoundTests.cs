using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.RetentionSamples;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>
/// 회차의 순서·수 세기·로그(LOG-001 BR-17, BR-20, BR-30~BR-37). 계약: <c>ILogFileStore.List</c>가 <c>IOException</c>·<c>UnauthorizedAccessException</c>을 던지면
/// 그 폴더만 빼고 L609를 남기고, 다른 예외는 <c>Run</c> 밖으로 그대로 던진다. 압축이 끝나면 라운드가 원본을 <c>Remove</c>로 지운다(지운 수에는 넣지 않는다).
/// </summary>
public sealed class RetentionRoundTests
{
    // Scenario: LOG-001/S-17 회차 처음에 지난 실행이 남긴 임시 압축 파일을 지운다
    [Fact]
    [Trait("Scenario", "LOG-001/S-17")]
    public void Run_LeftoverTemporaryFiles_RemovesOnlyTargetTemporaries()
    {
        var rig = new RetentionRig();
        rig.Main("agent-20261120.log", "agent-20261120.log.gz.tmp", "notes.gz.tmp", "agent-20261120.log.gz.gz.tmp").Sent("ldap-sent-20261120.log.gz.tmp");

        var result = rig.Run();

        Assert.Contains(Path.Combine(MainFolder, "agent-20261120.log.gz.tmp"), rig.Store.Removed);
        Assert.Contains(Path.Combine(SentFolder, "ldap-sent-20261120.log.gz.tmp"), rig.Store.Removed);
        Assert.DoesNotContain(rig.Store.Removed, path => path.EndsWith("notes.gz.tmp", StringComparison.Ordinal) || path.EndsWith(".gz.gz.tmp", StringComparison.Ordinal));
        Assert.Equal((1, 0, 0, 0), (result.Compressed, result.Deleted, result.Skipped, result.Failed));
    }

    // Scenario: LOG-001/S-21 줄어든 바이트는 지운 크기와 압축으로 줄어든 크기의 합이다
    [Fact]
    [Trait("Scenario", "LOG-001/S-21")]
    public void Run_CompressAndDelete_SumsReducedBytes()
    {
        var rig = new RetentionRig();
        rig.Store.Add(MainFolder, "agent-20261124.log", 1_000_000);
        rig.Store.Add(MainFolder, "agent-20261101.log.gz", 300_000);
        rig.Store.ScriptCompress("agent-20261124.log", StoreResult.Done(100_000));

        rig.Run();

        Assert.Equal(["로그 정리를 마쳤습니다 (압축 1개, 삭제 1개, 건너뜀 0개, 실패 0개, 줄어든 바이트 1200000)"], rig.Log.Infos);
    }

    // Scenario: LOG-001/S-33 폴더가 없으면 로그 없이 넘어가고 다른 폴더는 정리한다
    [Fact]
    [Trait("Scenario", "LOG-001/S-33")]
    public void Run_SentFolderMissing_CleansMainFolderQuietly()
    {
        var rig = new RetentionRig().Main("agent-20261101.log");

        rig.Run();

        Assert.False(rig.Store.Has(MainFolder, "agent-20261101.log"));
        Assert.Empty(rig.Log.Warnings);
        Assert.Empty(rig.Log.Errors);
    }

    // Scenario: LOG-001/S-34 목록을 읽지 못한 폴더만 빼고 L609는 성공할 때까지 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "LOG-001/S-34")]
    public void Run_MainListFails_SkipsThatFolderAndWarnsOnce()
    {
        var rig = new RetentionRig().Sent("rpc-sent-20261101.log");
        rig.Store.FailList(MainFolder, new UnauthorizedAccessException());

        rig.Run();
        rig.Run();

        Assert.False(rig.Store.Has(SentFolder, "rpc-sent-20261101.log"));
        Assert.Equal(1, rig.Log.Warnings.Count(line => line == $"로그 폴더를 읽지 못했습니다: {MainFolder} (UnauthorizedAccessException)"));
    }

    // Scenario: LOG-001/S-37 한 파일의 압축 실패는 같은 회차의 다른 파일을 막지 않는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-37")]
    public void Run_OneCompressionFails_OtherFilesAreStillProcessed()
    {
        var rig = new RetentionRig();
        rig.Store.Add(MainFolder, "agent-20261124.log", 2000);
        rig.Store.Add(MainFolder, "agent-20261123.log", 1000);
        rig.Store.Add(MainFolder, "agent-20261101.log", 4000);
        rig.Store.ScriptCompress("agent-20261124.log", StoreResult.Failed("IOException"));

        rig.Run();

        Assert.True(rig.Store.Has(MainFolder, "agent-20261123.log.gz"));
        Assert.False(rig.Store.Has(MainFolder, "agent-20261101.log"));
        Assert.Equal(["로그 파일을 압축하지 못했습니다: agent-20261124.log (IOException)"], rig.Log.Warnings);
        Assert.Equal(["로그 정리를 마쳤습니다 (압축 1개, 삭제 1개, 건너뜀 0개, 실패 1개, 줄어든 바이트 4500)"], rig.Log.Infos);
    }

    // Scenario: LOG-001/S-40 같은 파일·같은 원인의 압축 실패는 성공할 때까지 한 번만 알린다
    [Fact]
    [Trait("Scenario", "LOG-001/S-40")]
    public void Run_SameFailureRepeats_WarnsOncePerCauseUntilSuccess()
    {
        var rig = new RetentionRig().Main("agent-20261124.log");
        rig.Store.ScriptCompress(
            "agent-20261124.log",
            StoreResult.Failed("IOException"),
            StoreResult.Failed("IOException"),
            StoreResult.Failed("UnauthorizedAccessException"));

        for (var round = 0; round < 4; round++)
        {
            rig.Run();
        }

        Assert.Equal(1, rig.Log.Warnings.Count(line => line == "로그 파일을 압축하지 못했습니다: agent-20261124.log (IOException)"));
        Assert.Equal(1, rig.Log.Warnings.Count(line => line == "로그 파일을 압축하지 못했습니다: agent-20261124.log (UnauthorizedAccessException)"));
        Assert.True(rig.Store.Has(MainFolder, "agent-20261124.log.gz"));
    }

    // Scenario: LOG-001/S-41 정리 로그에는 파일 내용과 예외 메시지가 없다
    [Fact]
    [Trait("Scenario", "LOG-001/S-41")]
    public void Run_ContentAndExceptionMessage_NeverReachTheLog()
    {
        using var rig = new RealRetentionRig((output, _) => new FaultyOutputStream(output, 1, () => throw new IOException(@"C:\secret\EXC-MSG-42 쓰기 실패")));
        rig.Write("agent-20261124.log", "TOKEN-T-7731 CN=Alice,DC=corp\n");
        rig.Write("agent-20261101.log", "TOKEN-T-7731\n");

        rig.Run();

        Assert.NotEmpty(rig.Log.All);
        foreach (var secret in new[] { "TOKEN-T-7731", "CN=Alice", "EXC-MSG-42", rig.LogsFolder })
        {
            Assert.DoesNotContain(rig.Log.All, line => line.Contains(secret, StringComparison.Ordinal));
        }

        Assert.Contains("로그 파일을 압축하지 못했습니다: agent-20261124.log (IOException)", rig.Log.Warnings);
    }
}
