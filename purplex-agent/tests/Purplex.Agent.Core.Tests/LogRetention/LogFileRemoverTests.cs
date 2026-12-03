using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>실제 임시 폴더 위의 지우기 실패 다루기(LOG-001 BR-18·BR-19). 계약: <c>ILogFileStore.Remove</c>가 공유 위반을 <c>StoreResult.InUse()</c>, 그 밖의 실패를 <c>StoreResult.Failed(예외 형식 이름)</c>로 돌려준다.</summary>
public sealed class LogFileRemoverTests
{
    // Scenario: LOG-001/S-19 사용 중이라 지우지 못한 파일은 경고 없이 건너뛴다
    [Fact]
    [Trait("Scenario", "LOG-001/S-19")]
    public void Run_FileHeldWithoutDeleteSharing_SkipsWithoutWarning()
    {
        using var rig = new RealRetentionRig();
        var path = rig.Write("agent-20261101.log", "지우면 안 되는 중\n");
        using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        var result = rig.Run();

        Assert.True(File.Exists(path));
        Assert.Equal(1, result.Skipped);
        Assert.Empty(rig.Log.All);
    }

    // Scenario: LOG-001/S-20 읽기 전용이라 지우지 못한 파일은 L603을 남기고 다음 파일을 지운다
    [Fact]
    [Trait("Scenario", "LOG-001/S-20")]
    public void Run_ReadOnlyFile_WarnsOnceAndDeletesNextFile()
    {
        using var rig = new RealRetentionRig();
        var readOnly = rig.Write("agent-20261031.log.gz", "읽기 전용");
        rig.Write("agent-20261101.log", "지울 파일");
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);

        try
        {
            var result = rig.Run();

            Assert.Equal(["로그 파일을 지우지 못했습니다: agent-20261031.log.gz (UnauthorizedAccessException)"], rig.Log.Warnings);
            Assert.Equal(["agent-20261031.log.gz"], rig.FileNames());
            Assert.Equal((1, 1), (result.Failed, result.Deleted));
        }
        finally
        {
            File.SetAttributes(readOnly, FileAttributes.Normal);
        }
    }
}
