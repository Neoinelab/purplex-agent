using Purplex.Agent.Core.LogRetention;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>요약 로그 L601(LOG-001 BR-36). 계약: <c>RetentionLogText.Summary(RetentionRoundResult)</c>는 남길 줄을, 남기지 않을 때 null을 돌려준다.</summary>
public sealed class RetentionLogTextTests
{
    // Scenario: LOG-001/S-39 요약 L601은 압축·삭제·실패 중 하나라도 있을 때만 남는다
    [Theory]
    [Trait("Scenario", "LOG-001/S-39")]
    [InlineData(0, 0, 0, 0, 0L, null)]
    [InlineData(0, 0, 2, 0, 0L, null)]
    [InlineData(2, 0, 0, 0, 9000000L, "로그 정리를 마쳤습니다 (압축 2개, 삭제 0개, 건너뜀 0개, 실패 0개, 줄어든 바이트 9000000)")]
    [InlineData(0, 0, 1, 1, 0L, "로그 정리를 마쳤습니다 (압축 0개, 삭제 0개, 건너뜀 1개, 실패 1개, 줄어든 바이트 0)")]
    public void Summary_RoundCounts_LogsOnlyWhenSomethingHappened(int compressed, int deleted, int skipped, int failed, long bytes, string? expected)
    {
        var result = new RetentionRoundResult
        {
            Compressed = compressed,
            Deleted = deleted,
            Skipped = skipped,
            Failed = failed,
            ReducedBytes = bytes,
        };

        Assert.Equal(expected, RetentionLogText.Summary(result));
    }
}
