using System.Text;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.PlatformFilters;

/// <summary>
/// RPC-005 integration 시험의 공통 부분. 설정 값 platformFilters.enabled가 true일 때만 돌고, 인터페이스 UUID는 아무 RPC 서버도 쓰지 않는
/// platformFilters.unusedInterfaceUuid만 쓴다(BR-51). 공급자·하위 계층 GUID는 시험마다 새로 만든다.
/// </summary>
internal static class PlatformFilterSupport
{
    private const string SkipMarker = "[integration-skip] ";

    /// <summary>enabled가 비어 있거나 true가 아니면 그 케이스를 건너뜀으로 분류하는 예외를 던진다.</summary>
    public static void RequireEnabled()
    {
        var enabled = IntegrationValues.Require("platformFilters.enabled");
        if (!string.Equals(enabled, "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(SkipMarker + "platformFilters.enabled가 true가 아닙니다");
        }
    }

    public static string UnusedUuid()
    {
        RequireEnabled();
        return Guid.Parse(IntegrationValues.Require("platformFilters.unusedInterfaceUuid")).ToString("D");
    }

    public static PlatformFilterIdentity NewIdentity() => new(Guid.NewGuid(), Guid.NewGuid());

    /// <summary>시험용 정규화 문서에서 계획을 만든다. 규칙은 (이름, 동작, audit, match JSON) 순서다.</summary>
    public static PlatformFilterPlan Plan(params (string Name, string Action, bool Audit, string Match)[] rules)
    {
        var json = "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"metadata\":{},\"rules\":["
            + string.Join(",", rules.Select(rule => "{\"name\":\"" + rule.Name + "\",\"action\":\"" + rule.Action
                + "\",\"audit\":" + (rule.Audit ? "true" : "false") + ",\"target\":\"platform\",\"match\":" + rule.Match + "}")) + "]}";
        return PlatformFilterPlanner.Create(new UTF8Encoding(false).GetBytes(json), windowsAcceptsOpnum: true);
    }

    /// <summary>S-40의 계획: allow 2 / block 1 판정 필터와 block 규칙의 기록 필터 하나.</summary>
    public static PlatformFilterPlan BasicPlan(string uuid) => Plan(
        ("t-allow", "allow", false, "{\"uuid\":\"" + uuid + "\",\"ip\":\"10.0.70.5\"}"),
        ("t-block", "block", true, "{\"uuid\":\"" + uuid + "\",\"protocol\":\"remote\"}"));

    public static IEnumerable<string> Lines(PlatformFilterPlan plan) => plan.Decisions.Concat(plan.Audits).Select(filter => filter.Line);
}
