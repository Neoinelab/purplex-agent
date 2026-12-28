using Purplex.Agent.Core.PlatformFilters;
using static Purplex.Agent.Core.Tests.PlatformFilters.PlatformDocuments;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>정규화 문서의 <c>sid</c> 목록을 읽고 Windows 조건 하나로 옮긴다(RPC-007 BR-14, BR-15).</summary>
public sealed class RpcSidListPlanTests
{
    // Scenario: RPC-007/S-11 SID 여러 개는 허용 ACE 여러 개인 조건 하나가 된다
    [Fact]
    [Trait("Scenario", "RPC-007/S-11")]
    public void Create_SidList_PlansOneConditionWithOneAllowAcePerSid()
    {
        // Given
        var document = Document(Rule("R", "block", Match("[\"S-1-5-18\",\"S-1-5-32-544\"]")));
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        var decision = Assert.Single(plan.Decisions);
        var audit = Assert.Single(plan.Audits);
        Assert.Equal((1UL, 1UL), (decision.Weight, audit.Weight));
        WindowsCondition[] expected =
        [
            new(WindowsConditionField.InterfaceUuid, WindowsComparison.Equal, Reg),
            new(WindowsConditionField.RemoteUserToken, WindowsComparison.GrantsAccess, "O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-32-544)"),
        ];
        Assert.Equal(expected, decision.Conditions);
        Assert.Equal(expected, audit.Conditions);
        Assert.Equal($"block 1 uuid={Reg} sid=S-1-5-18,S-1-5-32-544 | R", decision.Line);
    }

    // Scenario: RPC-007/S-14 정규화 문서의 sid 모양이 기대와 다르면 위치를 알린다
    [Theory]
    [Trait("Scenario", "RPC-007/S-14")]
    [InlineData("\"S-1-5-18\"", "sid=S-1-5-18")]
    [InlineData("[\"S-1-5-18\",\"S-1-5-19\"]", "sid=S-1-5-18,S-1-5-19")]
    public void Read_CanonicalSidShape_KeepsTheSidsInOrder(string sidJson, string expected)
    {
        // Given
        var document = Document(Rule("R", "block", Match(sidJson)));
        // When
        var read = CanonicalRuleReader.Read(document);
        // Then
        Assert.True(read.Readable, read.ErrorLocation);
        var text = ConditionMapper.Map(Assert.Single(read.Rules).Match).Text;
        Assert.Equal($"uuid={Reg} {expected}", text);
    }

    // Scenario: RPC-007/S-14 정규화 문서의 sid 모양이 기대와 다르면 위치를 알린다
    [Theory]
    [Trait("Scenario", "RPC-007/S-14")]
    [InlineData("[]", "rules[0].match.sid")]
    [InlineData("[\"S-1-5-18\"]", "rules[0].match.sid")]
    [InlineData("5", "rules[0].match.sid")]
    [InlineData("[\"S-1-5-18\",5]", "rules[0].match.sid[1]")]
    public void Read_WrongSidShape_FailsAndNamesTheLocation(string sidJson, string location)
    {
        // Given
        var document = Document(Rule("R", "block", Match(sidJson)));
        // When
        var read = CanonicalRuleReader.Read(document);
        var failure = Assert.Throws<InvalidDataException>(() => PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true));
        // Then
        Assert.False(read.Readable);
        Assert.Equal(location, read.ErrorLocation);
        Assert.Equal($"정규화 문서를 읽지 못했습니다 ({location})", failure.Message);
    }

    private static string Match(string sidJson) => "{\"uuid\":\"" + Reg + "\",\"sid\":" + sidJson + "}";
}
