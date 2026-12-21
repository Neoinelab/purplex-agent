using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Injection.Tests;

/// <summary>보호 수준(PPL)과 서명 제한을 합치는 규칙. 어느 쪽이든 true면 주입할 수 없는 프로세스다.</summary>
public sealed class BlockedProcessCombineTests
{
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(null, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, null, true)]
    [InlineData(false, false, false)]
    [InlineData(false, null, false)]
    public void CombineBlocked_AnySideTrueOrBothFalse_FollowsRule(bool? level, bool? signature, bool expected)
    {
        Assert.Equal(expected, ProcessQueries.CombineBlocked(level, signature));
    }

    [Fact]
    public void CombineBlocked_LevelUnknownAndSignatureUnknown_StaysUnknown()
    {
        Assert.Null(ProcessQueries.CombineBlocked(null, null));
    }
}
