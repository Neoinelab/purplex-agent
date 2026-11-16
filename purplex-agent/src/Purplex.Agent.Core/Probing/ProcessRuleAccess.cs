namespace Purplex.Agent.Core.Probing;

/// <summary>토큰에서 읽은 그룹 SID와 속성 비트다.</summary>
public sealed record ProcessTokenGroup(string Sid, uint Attributes);

/// <summary>Windows 조회와 분리하여 규칙 통로를 사용할 대상 토큰을 판정한다.</summary>
public static class ProcessRuleAccess
{
    private const string SystemSid = "S-1-5-18";
    private const string ServiceSid = "S-1-5-80-0";
    private const uint Enabled = 0x00000004;
    private const uint DenyOnly = 0x00000010;

    public static bool? Classify(string? userSid, IReadOnlyList<ProcessTokenGroup>? groups)
    {
        if (string.IsNullOrEmpty(userSid))
        {
            return null;
        }

        if (string.Equals(userSid, SystemSid, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return groups?.Any(group => string.Equals(group.Sid, ServiceSid, StringComparison.OrdinalIgnoreCase) &&
            (group.Attributes & Enabled) != 0 && (group.Attributes & DenyOnly) == 0);
    }
}
