using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Offsets;

/// <summary>한 번 계산 포트 계약: <c>new OnceOffsetsSource(IHookOffsetsSource inner)</c>가 <see cref="IHookOffsetsSource"/>를 구현한다.</summary>
public sealed class OnceOffsetsSourceTests
{
    /// <summary>부를 때마다 다음 결과를 돌려주는 계산. 결과가 모자라면 마지막 것을 되풀이한다.</summary>
    private sealed class ChangingCalculation : IHookOffsetsSource
    {
        private readonly HookOffsets?[] _results;

        public ChangingCalculation(params HookOffsets?[] results)
        {
            _results = results;
        }

        public int Calls { get; private set; }

        public HookOffsets? Find() => _results[Math.Min(Calls++, _results.Length - 1)];
    }

    // Scenario: LDAP-002/S-14 첫 결과를 서비스가 끝날 때까지 돌려준다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-14")]
    [InlineData("성공", "실패")]
    [InlineData("실패", "성공")]
    public void Find_CalledThreeTimes_ReturnsFirstResultEachTimeAndCalculatesOnce(string first, string second)
    {
        var success = ScriptedRules.Offsets();
        var calculation = new ChangingCalculation(first == "성공" ? success : null, second == "성공" ? success : null);
        var source = new OnceOffsetsSource(calculation);

        var results = new[] { source.Find(), source.Find(), source.Find() };

        var expected = first == "성공" ? success : null;
        Assert.All(results, result => Assert.Same(expected, result));
        Assert.Equal(1, calculation.Calls);
    }
}
