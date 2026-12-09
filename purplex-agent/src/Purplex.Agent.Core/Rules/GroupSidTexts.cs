using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Rules;

/// <summary>그룹 SID의 상태 사유와 로그 L1~L4 문구(AGT-002 4절). 이름은 다듬어서 넣는다(RPC-001 BR-67).</summary>
internal static class GroupSidTexts
{
    private const int ListedNames = 10;

    public static string Warning(IReadOnlyList<string> sortedNames)
    {
        var listed = string.Join(", ", sortedNames.Take(ListedNames).Select(RpcInputText.Tidy));
        var rest = sortedNames.Count > ListedNames
            ? $" 외 {(sortedNames.Count - ListedNames).ToString(CultureInfo.InvariantCulture)}개"
            : string.Empty;
        return ApplyWarningTexts.GroupSidPrefix + listed + rest;
    }

    public static string Changed(string name, string? before, string after) =>
        $"그룹 SID가 바뀌어 LDAP 규칙을 다시 보냅니다: {RpcInputText.Tidy(name)} {before ?? "없음"} -> {after}";

    public static string Failed(string name, SidLookupStatus status) =>
        $"그룹 SID를 조회하지 못했습니다: {RpcInputText.Tidy(name)} ({(status == SidLookupStatus.NameNotFound ? "이름 없음" : "일시 실패")})";

    public static string Warned(string name) => $"그룹 SID 조회 실패를 상태에 경고로 올립니다: {RpcInputText.Tidy(name)}";

    public static string Recovered(string name) => $"그룹 SID 조회가 다시 성공했습니다: {RpcInputText.Tidy(name)}";
}
