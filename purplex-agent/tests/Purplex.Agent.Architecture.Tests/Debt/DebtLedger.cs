namespace Purplex.Agent.Architecture.Tests.Debt;

/// <summary>규칙 ID로 KnownDebt 목록을 찾는다. KnownDebt.cs는 사람 승인 지점이라 자료만 두고 조회는 여기서 한다.</summary>
internal static class DebtLedger
{
    public static IReadOnlyList<string> For(string ruleId) => ruleId switch
    {
        "A1" => KnownDebt.A1,
        "A2" => KnownDebt.A2,
        "A3" => KnownDebt.A3,
        "A4" => KnownDebt.A4,
        "A5" => KnownDebt.A5,
        "A6" => KnownDebt.A6,
        "A7" => KnownDebt.A7,
        "A8" => KnownDebt.A8,
        "A9" => KnownDebt.A9,
        "A10" => KnownDebt.A10,
        "A11" => KnownDebt.A11,
        "A12" => KnownDebt.A12,
        _ => throw new ArgumentOutOfRangeException(nameof(ruleId), ruleId, "KnownDebt에 없는 규칙 ID"),
    };

    /// <summary>부채 0 고정(BR-11). 0이면 빈 문자열.</summary>
    public static string TotalReport(int total) =>
        total == 0
            ? ""
            : $"[KnownDebt] 부채 항목 {total}건 — HAR-001은 부채 0에서 시작하며 항목을 더하려면 스펙 변경과 사람 승인이 필요합니다";
}
