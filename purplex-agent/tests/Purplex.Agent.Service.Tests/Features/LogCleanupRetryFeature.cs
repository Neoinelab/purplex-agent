using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.LogRetention;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 실패한 로그 정리는 다음 회차가 다시 한다. 다음 회차까지 가짜 시계를 1시간 옮겨 오래 걸리므로
/// <see cref="LogCleanupFeature"/>와 동시에 돌도록 클래스를 나눈다.
/// </summary>
public sealed class LogCleanupRetryFeature
{
    // Scenario: LOG-001/S-16 이름을 바꾼 뒤 원본을 지우지 못하면 다음 회차가 다시 압축하고 원본을 지운다
    [Fact]
    [Trait("Scenario", "LOG-001/S-16")]
    public async Task Round_OriginalRemovalDenied_NextRoundCompressesAgainAndRemoves()
    {
        // Given
        using var store = new WrappedLogFileStore(new LogFileStore());
        store.FailFirstRemove("agent-20261124.log", StoreResult.Failed("UnauthorizedAccessException"));
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        var original = LogCleanupRig.Write(rig.LogsFolder, "agent-20261124.log", "원본 내용 한글\n");
        var gz = original + ".gz";
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(61);
        // Then
        const string Warning = "로그 파일을 지우지 못했습니다: agent-20261124.log (UnauthorizedAccessException)";
        Assert.True(LogCleanupRig.WaitUntil(() => File.Exists(gz) && rig.Portal.Log.CountOf("WRN", Warning) == 1));
        Assert.True(File.Exists(original));
        rig.AdvanceSeconds(3600);
        Assert.True(LogCleanupRig.WaitUntil(() => !File.Exists(original)));
        Assert.Equal(["agent-20261124.log.gz"], Directory.GetFiles(rig.LogsFolder).Select(path => Path.GetFileName(path)));
        Assert.Equal("원본 내용 한글\n", System.Text.Encoding.UTF8.GetString(RetentionSamples.Unzip(gz)));
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", Warning));
    }

    // Scenario: LOG-001/S-38 회차에서 예상하지 못한 예외가 나면 L608만 남기고 다음 회차는 주기대로 돈다
    [Fact]
    [Trait("Scenario", "LOG-001/S-38")]
    public async Task Round_UnexpectedException_LogsL608AndNextRoundStillRuns()
    {
        // Given
        using var store = new WrappedLogFileStore(new LogFileStore());
        store.FailFirstList(new InvalidOperationException("시험용 예외"));
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        var path = LogCleanupRig.Write(rig.LogsFolder, "agent-20261101.log", "나이 31");
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(61);
        Assert.True(LogCleanupRig.WaitUntil(() => rig.Portal.Log.CountOf("ERR", "로그 정리 중 오류가 났습니다: InvalidOperationException") == 1));
        rig.AdvanceSeconds(3700 - 61);
        // Then
        Assert.True(LogCleanupRig.WaitUntil(() => !File.Exists(path)));
        Assert.Equal(1, rig.Portal.Log.CountOf("ERR", "로그 정리 중 오류가 났습니다: InvalidOperationException"));
        Assert.DoesNotContain(rig.Portal.Reasons, reason => reason.Contains("로그", StringComparison.Ordinal) || reason.Contains("cleanup", StringComparison.OrdinalIgnoreCase));
    }
}
