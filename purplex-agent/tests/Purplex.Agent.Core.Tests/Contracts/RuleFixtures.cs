using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>appendix-b/manifest.tsv의 한 줄: 예시 ID, 검증할 때 기대하는 kind, 통과/거부.</summary>
internal sealed record ManifestRow(string Id, RuleKind ExpectedKind, bool Accepted);

/// <summary>
/// contracts/rules/ 의 RULE-001 fixture를 읽는 테스트 지원 코드. 네이티브 fixture_catalog.h와 같은 규칙을 쓴다:
/// 줄 끝 LF·끝 줄바꿈 제거는 <see cref="ContractSamples"/>가 맡고, 기대값 파일의 줄은 비어 있지 않은 줄만 센다.
/// </summary>
internal static class RuleFixtures
{
    public static string Text(string pathBelowRules) => ContractSamples.ReadText("rules/" + pathBelowRules);

    public static byte[] Bytes(string pathBelowRules) => new UTF8Encoding(false).GetBytes(Text(pathBelowRules));

    public static IReadOnlyList<string> Lines(string pathBelowRules)
    {
        var text = Text(pathBelowRules);
        return text.Length == 0 ? Array.Empty<string>() : text.Split('\n');
    }

    /// <summary>normalize-context.tsv: 첫 줄 "updatedAt TAB Unix 초", 그 뒤 "sid TAB 이름 TAB SID".</summary>
    public static RuleNormalizationContext StandardContext()
    {
        var updatedAt = DateTimeOffset.UnixEpoch;
        var sidTable = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in Lines("normalize-context.tsv"))
        {
            var cells = line.Split('\t');
            if (cells is ["updatedAt", var seconds])
            {
                updatedAt = DateTimeOffset.FromUnixTimeSeconds(long.Parse(seconds, CultureInfo.InvariantCulture));
            }
            else if (cells is ["sid", var name, var sid])
            {
                sidTable[name] = sid;
            }
        }

        return new RuleNormalizationContext(updatedAt, sidTable);
    }

    public static IReadOnlyList<ManifestRow> Manifest() => Lines("appendix-b/manifest.tsv")
        .Select(line => line.Split('\t'))
        .Select(cells => new ManifestRow(
            cells[0],
            (RuleKind)int.Parse(cells[1], CultureInfo.InvariantCulture),
            cells[2] == "accepted"))
        .ToList();

    /// <summary>.summary.txt 형식: kind=이름, version=값 또는 null, rules=개수 세 줄.</summary>
    public static string SummaryText(RuleSummary summary) =>
        $"kind={summary.Kind}\nversion={summary.Version ?? "null"}\nrules={summary.RuleCount.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>.lookups.txt 형식: 종류 숫자(1 계정 이름, 2 SDDL 별칭), TAB, 값.</summary>
    public static IReadOnlyList<string> LookupLines(IEnumerable<RuleLookup> lookups) => lookups
        .Select(lookup => $"{(int)lookup.Kind}\t{lookup.Value}")
        .ToList();

    /// <summary>.hash 형식: 16자리 소문자 16진수.</summary>
    public static string HashText(ulong hash) => hash.ToString("x16", CultureInfo.InvariantCulture);

    public static string CanonicalText(RuleNormalizationResult result) => new UTF8Encoding(false).GetString(result.CanonicalBytes.Span);
}
