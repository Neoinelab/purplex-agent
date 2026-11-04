using Purplex.Agent.Architecture.Tests.Inspection;

namespace Purplex.Agent.Architecture.Tests.Debt;

/// <summary>
/// 현재 위반 키와 KnownDebt 목록을 서수 비교해 BR-7 형식의 실패 메시지를 만든다(빈 문자열 = 통과, BR-6).
/// 머리 <c>[ID 이름]</c>는 tools/fault-injection.ps1이 찾는 문자열이다(BR-48).
/// </summary>
internal static class DebtComparison
{
    // 게이트 보고가 출력 끝 60줄만 담으므로 블록마다 30줄로 자른다(GateRunner.ps1).
    private const int BlockLimit = 30;

    public static string Report(DesignRule rule, IReadOnlyList<Violation> current, IReadOnlyList<string> debt)
    {
        var details = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var violation in current)
        {
            details.TryAdd(violation.Key, violation.Detail);
        }

        var listed = new HashSet<string>(debt, StringComparer.Ordinal);
        var added = details.Keys.Where(k => !listed.Contains(k)).Select(k => Line(k, details[k]));
        var resolved = listed.Where(k => !details.ContainsKey(k)).Select(k => Line(k, null));
        var duplicated = debt.GroupBy(k => k, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => Line(g.Key, null));
        var head = $"[{rule.Id} {rule.Name}]";
        var lines = new List<string>();
        AddBlock(lines, ($"{head} 새 위반 {{0}}건 — 코드를 고치세요(KnownDebt에 더하지 않습니다)", added));
        AddBlock(lines, ($"{head} 해소된 부채 {{0}}건 — KnownDebt.cs의 {rule.Id} 목록에서 지우세요", resolved));
        AddBlock(lines, ($"{head} KnownDebt 중복 항목 {{0}}건", duplicated));
        return string.Join('\n', lines);
    }

    private static (string Key, string Text) Line(string key, string? detail) =>
        (key, detail is null ? $"  {key}" : $"  {key}  ({detail})");

    private static void AddBlock(List<string> lines, (string Title, IEnumerable<(string Key, string Text)> Entries) block)
    {
        var entries = block.Entries.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Text).ToList();
        if (entries.Count == 0)
        {
            return;
        }

        lines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, block.Title, entries.Count));
        lines.AddRange(entries.Take(BlockLimit));
        if (entries.Count > BlockLimit)
        {
            lines.Add($"  … 외 {entries.Count - BlockLimit}건");
        }
    }
}
