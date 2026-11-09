using System.Globalization;

namespace Purplex.Agent.Core.Applying;

/// <summary>적용 실패 사유 문구(BR-74). 글자가 상태 응답에 그대로 나간다.</summary>
internal static class ApplyReasonTexts
{
    private const string Prefix = "LDAP rules not applied by hook: ";

    public static string Rejected(ulong sequence, string documentHash, string reason) =>
        $"{Prefix}DLL이 거부함 (일련번호 {Number(sequence)}, 해시 {documentHash}): {reason}";

    public static string TimedOut(ulong sequence, TimeSpan timeout) =>
        $"{Prefix}보고 시간 초과 (일련번호 {Number(sequence)}, {Number((ulong)timeout.TotalSeconds)}초)";

    public static string NotApplied(string detail) => $"{Prefix}{detail}";

    public static string Mismatch(ulong sequence) => $"{Prefix}해시 불일치 (일련번호 {Number(sequence)})";

    private static string Number(ulong value) => value.ToString(CultureInfo.InvariantCulture);
}
