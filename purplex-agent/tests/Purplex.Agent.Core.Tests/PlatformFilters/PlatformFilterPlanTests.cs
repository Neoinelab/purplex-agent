using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Contracts;
using static Purplex.Agent.Core.Tests.PlatformFilters.PlatformDocuments;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// 필터 계획 만들기(RPC-005 BR-4~12). 계약: <c>PlatformFilterPlanner.Create(ReadOnlyMemory&lt;byte&gt; 정규화문서, bool windowsAcceptsOpnum)</c>가
/// <c>PlatformFilterPlan</c>(Decisions, Audits, Skipped)을 돌려준다. 순수 계산이라 파일·OS·시계를 쓰지 않는다.
/// </summary>
public sealed class PlatformFilterPlanTests
{
    private static string B3Path => "appendix-b/b3.canonical.json";

    // Scenario: RPC-005/S-02 allow 규칙을 파일 순서대로 먼저, block 규칙을 파일 순서대로 다음에 두고 가중치를 n부터 매긴다
    [Fact]
    [Trait("Scenario", "RPC-005/S-02")]
    public void Create_AllowsThenBlocksInFileOrder_WeightsCountDownFromN()
    {
        // Given
        var document = Document(
            Rule("A", "block", "{\"uuid\":\"" + Efs + "\"}"),
            Rule("B", "allow", "{\"uuid\":\"" + Reg + "\",\"ip\":\"10.0.70.5\"}"),
            Rule("C", "block", "{\"uuid\":\"" + Reg + "\"}"),
            Rule("D", "allow", "{\"uuid\":\"" + Reg + "\",\"ip\":\"10.0.70.6\"}"));
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(
            [("B", 4UL, PlatformFilterAction.Permit), ("D", 3UL, PlatformFilterAction.Permit), ("A", 2UL, PlatformFilterAction.Block), ("C", 1UL, PlatformFilterAction.Block)],
            plan.Decisions.Select(filter => (filter.RuleName, filter.Weight, filter.Action)));
    }

    // Scenario: RPC-005/S-03 규칙 조건을 Windows 조건으로 옮긴다
    [Theory]
    [Trait("Scenario", "RPC-005/S-03")]
    [InlineData("uuid")]
    [InlineData("opnum")]
    [InlineData("ipv4")]
    [InlineData("ipv4-cidr")]
    [InlineData("ipv6")]
    [InlineData("ipv6-cidr")]
    [InlineData("tcp")]
    [InlineData("named-pipe")]
    [InlineData("http")]
    [InlineData("local-rpc")]
    [InlineData("remote")]
    [InlineData("sid")]
    public void Create_SingleBlockRule_MapsMatchToWindowsConditions(string row)
    {
        // Given
        var (match, expected) = ConditionRows[row];
        var document = Document(Rule("조건 시험", "block", match));
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(expected, Assert.Single(plan.Decisions).Conditions);
    }

    // Scenario: RPC-005/S-04 audit이 참인 규칙만 같은 조건과 가중치의 기록 필터를 감사 하위 계층에 둔다
    [Fact]
    [Trait("Scenario", "RPC-005/S-04")]
    public void Create_OnlyAuditTrueRule_GetsAuditFilterInRpcAuditSublayer()
    {
        // Given
        var document = Document(
            Rule("B", "allow", "{\"uuid\":\"" + Reg + "\",\"ip\":\"10.0.70.5\"}", audit: false),
            Rule("A", "block", "{\"uuid\":\"" + Efs + "\",\"protocol\":\"remote\"}", audit: true));
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(
            [$"allow 2 uuid={Reg} ip=10.0.70.5 | B", $"block 1 uuid={Efs} protocol=remote | A"],
            plan.Decisions.Select(filter => filter.Line));
        Assert.All(plan.Decisions, filter => Assert.Equal(PlatformSublayer.Own, filter.Sublayer));
        var audit = Assert.Single(plan.Audits);
        Assert.Equal($"audit 1 uuid={Efs} protocol=remote | A", audit.Line);
        Assert.Equal(PlatformSublayer.RpcAudit, audit.Sublayer);
        Assert.Equal(PlatformFilterAction.Permit, audit.Action);
        Assert.Equal(1UL, audit.RawContext);
    }

    // Scenario: RPC-005/S-05 Windows가 opnum 조건을 받지 않으면 opnum 규칙만 빼고 가중치를 빈틈없이 다시 매긴다
    [Fact]
    [Trait("Scenario", "RPC-005/S-05")]
    public void Create_WindowsRejectsOpnum_DropsOnlyOpnumRuleAndRenumbersWeights()
    {
        // Given
        var document = OpnumMixedDocument();
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: false);
        // Then
        Assert.Equal(
            [$"allow 2 uuid={Reg} ip=10.0.70.5 | 관리 허용", $"block 1 uuid={Efs} protocol=remote | EFS 차단"],
            plan.Decisions.Select(filter => filter.Line));
        Assert.Equal(["관리 허용", "EFS 차단"], plan.Audits.Select(filter => filter.RuleName));
        Assert.Equal(new SkippedRule("DCSync 차단", "rules[1]", SkipReason.Opnum), Assert.Single(plan.Skipped));
        var everyFilter = plan.Decisions.Concat(plan.Audits);
        Assert.DoesNotContain(everyFilter, filter => filter.Conditions.Any(condition =>
            condition.Field == WindowsConditionField.InterfaceUuid && condition.Value == Drs));
    }

    // Scenario: RPC-005/S-06 Windows가 opnum 조건을 받으면 opnum 규칙을 그대로 만든다
    [Fact]
    [Trait("Scenario", "RPC-005/S-06")]
    public void Create_WindowsAcceptsOpnum_KeepsOpnumRule()
    {
        // Given
        var document = OpnumMixedDocument();
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(
            [
                $"allow 3 uuid={Reg} ip=10.0.70.5 | 관리 허용",
                $"block 2 uuid={Drs} opnum=3 | DCSync 차단",
                $"block 1 uuid={Efs} protocol=remote | EFS 차단",
            ],
            plan.Decisions.Select(filter => filter.Line));
        Assert.Empty(plan.Skipped);
    }

    // Scenario: RPC-005/S-07 조건 없는 block 규칙은 필터로 만들지 않는다
    [Fact]
    [Trait("Scenario", "RPC-005/S-07")]
    public void Create_BlockRuleWithoutMatch_IsSkippedWithNoConditionReason()
    {
        // Given
        var document = Document(
            Rule("EFS 차단", "block", "{\"uuid\":\"" + Efs + "\",\"protocol\":\"remote\"}"),
            Rule("기본 차단", "block", matchJson: null));
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal([$"block 1 uuid={Efs} protocol=remote | EFS 차단"], plan.Decisions.Select(filter => filter.Line));
        Assert.Equal(["EFS 차단"], plan.Audits.Select(filter => filter.RuleName));
        Assert.Equal(new SkippedRule("기본 차단", "rules[1]", SkipReason.NoCondition), Assert.Single(plan.Skipped));
        Assert.All(plan.Decisions.Concat(plan.Audits), filter => Assert.NotEmpty(filter.Conditions));
    }

    // Scenario: RPC-005/S-08 같은 문서와 같은 판별 결과로 만든 계획은 늘 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-08")]
    public void Create_SameDocumentTwice_GivesIdenticalPlans()
    {
        // Given
        var document = RuleFixtures.Bytes(B3Path);
        // When
        var first = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        var second = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(Describe(first), Describe(second));
    }

    // Scenario: RPC-005/S-09 필터의 표시 이름과 설명과 공급자가 정해진 대로다
    [Fact]
    [Trait("Scenario", "RPC-005/S-09")]
    public void Create_B3_NamesDescriptionsAndProviderFollowTheSpec()
    {
        // Given
        var document = RuleFixtures.Bytes(B3Path);
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        var decision = Assert.Single(plan.Decisions, filter => filter.RuleName == "EFSRPC 원격 호출 차단");
        var audit = Assert.Single(plan.Audits, filter => filter.RuleName == "EFSRPC 원격 호출 차단");
        Assert.Equal("Purplex RPC rule: EFSRPC 원격 호출 차단", decision.DisplayName);
        Assert.Equal("Purplex RPC audit: EFSRPC 원격 호출 차단", audit.DisplayName);
        Assert.Equal("rules[0]", decision.Description);
        Assert.Equal("rules[0]", audit.Description);
        // 공급자는 계획이 아니라 어댑터가 정한다(리뷰 Minor 5). 실제로 쓰이는 공급자 값은 S-40이 확인한다.
    }

    // Scenario: RPC-005/S-09 필터의 표시 이름과 설명과 공급자가 정해진 대로다
    [Fact]
    [Trait("Scenario", "RPC-005/S-09")]
    public void OperationalIds_AreDistinctRandomGuidsWithSpecNames()
    {
        // Given
        var keys = new[] { PlatformFilterIds.ProviderKey, PlatformFilterIds.SublayerKey, PlatformFilterIds.ProbeInterfaceUuid };
        // When
        // Then
        Assert.Equal(3, keys.Distinct().Count());
        Assert.All(keys, key => Assert.Equal('4', key.ToString("D")[14]));
        Assert.Equal("Purplex Agent", PlatformFilterIds.ProviderName);
        Assert.Equal("Purplex RPC platform rules", PlatformFilterIds.SublayerName);
        Assert.Equal("Purplex RPC opnum probe", PlatformFilterIds.ProbeFilterName);
        Assert.Equal(0x8000UL, PlatformFilterIds.SublayerWeight);
    }

    private static readonly Dictionary<string, (string Match, WindowsCondition[] Conditions)> ConditionRows = new()
    {
        ["uuid"] = (Json(Reg), [Uuid(Reg)]),
        ["opnum"] = ("{\"uuid\":\"" + Drs + "\",\"opnum\":3}", [Uuid(Drs), new(WindowsConditionField.Opnum, WindowsComparison.Equal, "3")]),
        ["ipv4"] = (Json(Reg, "ip", "10.0.70.5"), [Uuid(Reg), new(WindowsConditionField.RemoteAddressV4, WindowsComparison.Equal, "10.0.70.5")]),
        ["ipv4-cidr"] = (Json(Reg, "ip", "10.0.0.0/24"), [Uuid(Reg), new(WindowsConditionField.RemoteAddressV4, WindowsComparison.InRange, "10.0.0.0/255.255.255.0")]),
        ["ipv6"] = (Json(Reg, "ip", "2001:db8::1"), [Uuid(Reg), new(WindowsConditionField.RemoteAddressV6, WindowsComparison.Equal, "2001:db8::1")]),
        ["ipv6-cidr"] = (Json(Reg, "ip", "2001:db8::/32"), [Uuid(Reg), new(WindowsConditionField.RemoteAddressV6, WindowsComparison.InRange, "2001:db8::/32")]),
        ["tcp"] = (Json(Reg, "protocol", "ncacn_ip_tcp"), [Uuid(Reg), Protocol(WindowsComparison.Equal, "Tcp")]),
        ["named-pipe"] = (Json(Reg, "protocol", "ncacn_np"), [Uuid(Reg), Protocol(WindowsComparison.Equal, "NamedPipe")]),
        ["http"] = (Json(Reg, "protocol", "ncacn_http"), [Uuid(Reg), Protocol(WindowsComparison.Equal, "Http")]),
        ["local-rpc"] = (Json(Reg, "protocol", "ncalrpc"), [Uuid(Reg), Protocol(WindowsComparison.Equal, "LocalRpc")]),
        ["remote"] = (Json(Efs, "protocol", "remote"), [Uuid(Efs), Protocol(WindowsComparison.NotEqual, "LocalRpc")]),
        ["sid"] = (Json(Reg, "sid", "S-1-5-32-544"), [Uuid(Reg), new(WindowsConditionField.RemoteUserToken, WindowsComparison.GrantsAccess, "O:SYG:SYD:(A;;CC;;;S-1-5-32-544)")]),
    };

    private static string Json(string uuid, string? key = null, string? value = null) =>
        key is null ? "{\"uuid\":\"" + uuid + "\"}" : "{\"uuid\":\"" + uuid + "\",\"" + key + "\":\"" + value + "\"}";

    private static WindowsCondition Uuid(string value) => new(WindowsConditionField.InterfaceUuid, WindowsComparison.Equal, value);

    private static WindowsCondition Protocol(WindowsComparison comparison, string value) => new(WindowsConditionField.RpcProtocol, comparison, value);

    private static IEnumerable<string> Describe(PlatformFilterPlan plan) =>
        plan.Decisions.Concat(plan.Audits)
            .Select(filter => $"{filter.Line}#{filter.Weight}#{filter.Action}#{filter.Sublayer}#{filter.RuleLocation}#"
                + string.Join(';', filter.Conditions.Select(condition => $"{condition.Field}/{condition.Comparison}/{condition.Value}")))
            .Concat(plan.Skipped.Select(skipped => $"skip {skipped.RuleName}#{skipped.RuleLocation}#{skipped.Reason}"));
}
