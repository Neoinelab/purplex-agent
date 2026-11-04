using Purplex.Agent.Architecture.Tests.Inspection;

namespace Purplex.Agent.Architecture.Tests.Debt;

public sealed class DebtComparisonTests
{
    private static readonly DesignRule StaticRule = DesignRules.Get("A4");

    // Scenario: HAR-001/S-04 위반 집합과 부채 목록이 같으면 통과한다
    [Theory]
    [Trait("Scenario", "HAR-001/S-04")]
    [InlineData(new string[0], new string[0])]
    [InlineData(new[] { "N.T::_a" }, new[] { "N.T::_a" })]
    public void Report_ViolationsEqualDebt_IsEmpty(string[] current, string[] debt)
    {
        var report = DebtComparison.Report(StaticRule, current.Select(k => new Violation(k)).ToList(), debt);

        Assert.Equal("", report);
    }

    // Scenario: HAR-001/S-05 새 위반은 규칙 머리와 함께 실패한다
    [Fact]
    [Trait("Scenario", "HAR-001/S-05")]
    public void Report_NewViolations_ListsSortedKeysWithDetailUnderRuleHead()
    {
        Violation[] current = [new("N.IBig", "멤버 9개"), new("N.IAlpha", "멤버 8개")];

        var report = DebtComparison.Report(DesignRules.Get("A7"), current, []);

        Assert.Equal(
            "[A7 인터페이스 크기] 새 위반 2건 — 코드를 고치세요(KnownDebt에 더하지 않습니다)\n"
            + "  N.IAlpha  (멤버 8개)\n"
            + "  N.IBig  (멤버 9개)",
            report);
    }

    // Scenario: HAR-001/S-06 해소된 부채가 목록에 남아 있으면 실패한다
    [Fact]
    [Trait("Scenario", "HAR-001/S-06")]
    public void Report_DebtNoLongerViolated_AsksToRemoveIt()
    {
        var report = DebtComparison.Report(StaticRule, [], ["N.T::_a"]);

        var lines = report.Split('\n');
        Assert.Equal("[A4 가변 static 금지] 해소된 부채 1건 — KnownDebt.cs의 A4 목록에서 지우세요", lines[0]);
        Assert.Equal("  N.T::_a", lines[1]);
        Assert.Equal(2, lines.Length);
    }

    // Scenario: HAR-001/S-07 새 위반·해소·중복이 함께 있으면 세 블록을 정해진 순서로 쓴다
    [Fact]
    [Trait("Scenario", "HAR-001/S-07")]
    public void Report_NewResolvedAndDuplicate_WritesThreeBlocksInOrder()
    {
        Violation[] current = [new("N.T::_b"), new("N.T::_c")];

        var report = DebtComparison.Report(StaticRule, current, ["N.T::_a", "N.T::_c", "N.T::_c"]);

        Assert.Equal(
            "[A4 가변 static 금지] 새 위반 1건 — 코드를 고치세요(KnownDebt에 더하지 않습니다)\n"
            + "  N.T::_b\n"
            + "[A4 가변 static 금지] 해소된 부채 1건 — KnownDebt.cs의 A4 목록에서 지우세요\n"
            + "  N.T::_a\n"
            + "[A4 가변 static 금지] KnownDebt 중복 항목 1건\n"
            + "  N.T::_c",
            report);
    }

    // Scenario: HAR-001/S-08 한 블록이 30건을 넘으면 나머지를 한 줄로 줄인다
    [Fact]
    [Trait("Scenario", "HAR-001/S-08")]
    public void Report_MoreThanThirtyInBlock_SummarizesRemainder()
    {
        var current = Enumerable.Range(0, 45).Reverse().Select(i => new Violation($"N.T::_f{i:00}")).ToList();

        var lines = DebtComparison.Report(StaticRule, current, []).Split('\n');

        Assert.Equal("[A4 가변 static 금지] 새 위반 45건 — 코드를 고치세요(KnownDebt에 더하지 않습니다)", lines[0]);
        Assert.Equal(Enumerable.Range(0, 30).Select(i => $"  N.T::_f{i:00}"), lines.Skip(1).Take(30));
        Assert.Equal("  … 외 15건", lines[31]);
        Assert.Equal(32, lines.Length);
    }
}
