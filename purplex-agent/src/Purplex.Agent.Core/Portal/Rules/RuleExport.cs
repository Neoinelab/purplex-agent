namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>선적재 REST 요청 주소(BR-37).</summary>
public static class RuleExportAddress
{
    /// <summary>agentId는 RFC 3986 예약되지 않은 글자 밖을 %XX(대문자)로 바꾼다. portalUrl 끝의 /는 뗀다.</summary>
    public static string Build(string portalUrl, string agentId, RuleDeployKind kind)
    {
        ArgumentNullException.ThrowIfNull(portalUrl);
        ArgumentNullException.ThrowIfNull(agentId);
        var escaped = Uri.EscapeDataString(agentId);
        return $"{portalUrl.TrimEnd('/')}/api/rule/config/export?agent_id={escaped}&kind={RuleKindText.DocumentKind(kind)}";
    }
}

/// <summary>Retry: 5초 뒤 다시(최대 3번). UseDisk: 다시 시도하지 않고 디스크로(D7). NoRules: 본문 0바이트(D9). Succeeded: 받기 성공.</summary>
public enum RuleExportNext
{
    Retry,
    UseDisk,
    NoRules,
    Succeeded,
}

/// <summary>Cause는 D6·D7의 원인 글자. Succeeded이면 빈 글자이다.</summary>
public sealed record RuleExportVerdict(RuleExportNext Next, string Cause);
