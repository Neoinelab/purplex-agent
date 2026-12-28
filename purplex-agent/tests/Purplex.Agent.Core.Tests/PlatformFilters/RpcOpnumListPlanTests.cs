using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Fakes;
using static Purplex.Agent.Core.Tests.PlatformFilters.PlatformDocuments;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary><c>opnum</c> 목록을 opnum마다 필터 하나로 옮기고 알림은 규칙 단위로 둔다(RPC-008 BR-12~BR-18). 필터 엔진은 부르지 않는다.</summary>
public sealed class RpcOpnumListPlanTests
{
    private const string Scm = "367abb81-9844-35f1-ad32-98f038001003";

    // Scenario: RPC-008/S-10 목록 규칙은 가중치가 같은 필터 여러 개가 되고 다른 규칙의 가중치는 그대로다
    [Fact]
    [Trait("Scenario", "RPC-008/S-10")]
    public void Create_OpnumList_PlansOneFilterPerOpnumWithTheRulesWeight()
    {
        // Given
        var document = ThreeRules();
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(
            [
                $"block 3 uuid={Efs} protocol=remote | A",
                $"block 2 uuid={Scm} opnum=19 | B",
                $"block 2 uuid={Scm} opnum=12 | B",
                $"block 2 uuid={Scm} opnum=24 | B",
                $"block 1 uuid={Reg} | C",
            ],
            plan.Decisions.Select(filter => filter.Line));
        Assert.Equal(
            [
                $"audit 3 uuid={Efs} protocol=remote | A",
                $"audit 2 uuid={Scm} opnum=19 | B",
                $"audit 2 uuid={Scm} opnum=12 | B",
                $"audit 2 uuid={Scm} opnum=24 | B",
            ],
            plan.Audits.Select(filter => filter.Line));
        Assert.Equal([3UL, 2UL, 2UL, 2UL, 1UL], plan.Decisions.Select(filter => filter.Weight));
        Assert.Equal([3UL, 2UL, 2UL, 2UL], plan.Audits.Select(filter => filter.Weight));

        var decisions = plan.Decisions.Where(filter => filter.RuleName == "B").ToList();
        var audits = plan.Audits.Where(filter => filter.RuleName == "B").ToList();
        string[] opnums = ["19", "12", "24"];
        foreach (var filters in new[] { decisions, audits })
        {
            Assert.Equal(opnums.Length, filters.Count);
            for (var position = 0; position < opnums.Length; position++)
            {
                WindowsCondition[] expected =
                [
                    new(WindowsConditionField.InterfaceUuid, WindowsComparison.Equal, Scm),
                    new(WindowsConditionField.Opnum, WindowsComparison.Equal, opnums[position]),
                ];
                Assert.Equal(expected, filters[position].Conditions);
            }
        }

        Assert.All(decisions, filter => Assert.Equal("Purplex RPC rule: B", filter.DisplayName));
        Assert.All(audits, filter => Assert.Equal("Purplex RPC audit: B", filter.DisplayName));
        Assert.All(decisions.Concat(audits), filter => Assert.Equal("rules[1]", filter.Description));
    }

    // Scenario: RPC-008/S-11 opnum을 받지 않는 Windows에서는 목록 규칙을 통째로 한 번만 뺀다
    [Fact]
    [Trait("Scenario", "RPC-008/S-11")]
    public void Create_WindowsRejectsOpnum_SkipsTheListRuleOnce()
    {
        // Given
        var document = ThreeRules();
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: false);
        // Then
        Assert.Equal(
            [$"block 2 uuid={Efs} protocol=remote | A", $"block 1 uuid={Reg} | C"],
            plan.Decisions.Select(filter => filter.Line));
        Assert.Equal([$"audit 2 uuid={Efs} protocol=remote | A"], plan.Audits.Select(filter => filter.Line));
        Assert.Equal(new SkippedRule("B", "rules[1]", SkipReason.Opnum), Assert.Single(plan.Skipped));
    }

    // Scenario: RPC-008/S-12 적용 로그는 규칙 수와 필터 수를 따로 적고 뺀 규칙은 한 번만 알린다
    [Theory]
    [Trait("Scenario", "RPC-008/S-12")]
    [InlineData(true, "규칙 3개, 판정 필터 5개, 기록 필터 4개", null, null)]
    [InlineData(
        false,
        "규칙 3개, 판정 필터 2개, 기록 필터 1개",
        "Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: B",
        "RPC platform filters partially applied: 규칙 1개를 만들지 않았습니다 (B)")]
    public void Applied_ListRule_LogsFilterCountsAndReportsTheSkippedRuleOnce(bool accepts, string counts, string? warning, string? reason)
    {
        // Given
        var log = new ListAgentLog();
        var reasons = new StatusReasons(log);
        var plan = PlatformFilterPlanner.Create(ThreeRules(), accepts);
        // When
        new PlatformFilterReporter(log, reasons).Applied(plan, "0123456789abcdef");
        // Then
        Assert.Equal([$"Windows 내장 RPC 필터를 적용했습니다 ({counts}, 해시 0123456789abcdef)"], log.Infos);
        Assert.Equal(warning is null ? [] : new[] { warning, "상태 사유: " + reason }, log.Warnings);
        Assert.Equal(reason, reasons.Get(StatusReasonSlot.PlatformFilters));
    }

    // Scenario: RPC-008/S-13 정규화 문서의 opnum 모양이 기대와 다르면 위치를 알린다
    [Theory]
    [Trait("Scenario", "RPC-008/S-13")]
    [InlineData("3", "3")]
    [InlineData("[12,3]", "12,3")]
    public void Read_CanonicalOpnumShape_KeepsTheOpnumsInOrder(string opnumJson, string opnums)
    {
        // Given
        var document = OneRule(opnumJson);
        // When
        var read = CanonicalRuleReader.Read(document);
        // Then
        Assert.True(read.Readable, read.ErrorLocation);
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        Assert.Equal(
            opnums.Split(',').Select(opnum => $"block 1 uuid={Scm} opnum={opnum} | R"),
            plan.Decisions.Select(filter => filter.Line));
    }

    // Scenario: RPC-008/S-13 정규화 문서의 opnum 모양이 기대와 다르면 위치를 알린다
    [Theory]
    [Trait("Scenario", "RPC-008/S-13")]
    [InlineData("[]", "rules[0].match.opnum")]
    [InlineData("[3]", "rules[0].match.opnum")]
    [InlineData("\"3\"", "rules[0].match.opnum")]
    [InlineData("[3,\"4\"]", "rules[0].match.opnum[1]")]
    [InlineData("[3,null]", "rules[0].match.opnum[1]")]
    [InlineData("[3.5,4]", "rules[0].match.opnum[0]")]
    public void Read_WrongOpnumShape_FailsAndNamesTheLocation(string opnumJson, string location)
    {
        // Given
        var document = OneRule(opnumJson);
        // When
        var read = CanonicalRuleReader.Read(document);
        var failure = Assert.Throws<InvalidDataException>(() => PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true));
        // Then
        Assert.False(read.Readable);
        Assert.Equal(location, read.ErrorLocation);
        Assert.Equal($"정규화 문서를 읽지 못했습니다 ({location})", failure.Message);
    }

    /// <summary>시나리오의 "세 규칙 문서": (0) platform A, (1) both B(opnum 셋), (2) audit 꺼진 platform C.</summary>
    private static byte[] ThreeRules() => Document(
        Rule("A", "block", "{\"uuid\":\"" + Efs + "\",\"protocol\":\"remote\"}"),
        Rule("B", "block", "{\"uuid\":\"" + Scm + "\",\"opnum\":[19,12,24]}", targetJson: "\"both\""),
        Rule("C", "block", "{\"uuid\":\"" + Reg + "\"}", audit: false));

    private static byte[] OneRule(string opnumJson) =>
        Document(Rule("R", "block", "{\"uuid\":\"" + Scm + "\",\"opnum\":" + opnumJson + "}"));
}
