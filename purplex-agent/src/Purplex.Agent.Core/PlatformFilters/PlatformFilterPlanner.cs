namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// 정규화 문서에서 필터 계획을 만드는 순수 계산(BR-4~12). 파일·OS·시계를 쓰지 않는다.
/// allow 규칙을 파일 순서대로 먼저, block 규칙을 다음에 두고 가중치를 n부터 매겨 Windows에서도 허용 우선이 되게 한다.
/// n은 필터 수가 아니라 규칙 수다. 한 규칙의 필터들은 가중치가 같다(RPC-008 BR-14).
/// </summary>
public static class PlatformFilterPlanner
{
    /// <summary>문서를 읽지 못하면 <see cref="InvalidDataException"/>. 정상 경로는 <see cref="CanonicalRuleReader"/> 결과를 <see cref="Build"/>에 넘긴다.</summary>
    public static PlatformFilterPlan Create(ReadOnlyMemory<byte> canonicalDocument, bool windowsAcceptsOpnum)
    {
        var rules = CanonicalRuleReader.Read(canonicalDocument);
        return rules.Readable
            ? Build(rules.Rules, windowsAcceptsOpnum)
            : throw new InvalidDataException($"정규화 문서를 읽지 못했습니다 ({rules.ErrorLocation})");
    }

    public static PlatformFilterPlan Build(IReadOnlyList<CanonicalRule> rules, bool windowsAcceptsOpnum)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var skipped = new List<SkippedRule>();
        var kept = new List<CanonicalRule>();
        foreach (var rule in rules.Where(candidate => candidate.IsAllow).Concat(rules.Where(candidate => !candidate.IsAllow)))
        {
            if (SkipReasonOf(rule, windowsAcceptsOpnum) is { } reason)
            {
                skipped.Add(new SkippedRule(rule.Name, rule.Location, reason));
                continue;
            }

            kept.Add(rule);
        }

        var placed = kept.SelectMany((rule, position) => ConditionMapper.MapEach(rule.Match)
            .Select(mapped => (Rule: rule, Conditions: mapped, Weight: (ulong)(kept.Count - position)))).ToList();
        var decisions = placed.Select(item => Decision(item.Rule, item.Conditions, item.Weight)).ToList();
        var audits = placed.Where(item => item.Rule.Audit).Select(item => Audit(item.Rule, item.Conditions, item.Weight)).ToList();
        return new PlatformFilterPlan(decisions, audits, [.. skipped.OrderBy(entry => OriginalIndex(rules, entry))])
        {
            RuleCount = rules.Count,
        };
    }

    private static int OriginalIndex(IReadOnlyList<CanonicalRule> rules, SkippedRule skipped) =>
        rules.First(rule => rule.Location == skipped.RuleLocation).Index;

    private static SkipReason? SkipReasonOf(CanonicalRule rule, bool windowsAcceptsOpnum)
    {
        if (rule.Match.IsEmpty)
        {
            return SkipReason.NoCondition;
        }

        return rule.Match.Opnums is not null && !windowsAcceptsOpnum ? SkipReason.Opnum : null;
    }

    private static PlannedFilter Decision(CanonicalRule rule, MappedConditions mapped, ulong weight) => new()
    {
        Kind = rule.IsAllow ? PlatformFilterKind.Allow : PlatformFilterKind.Block,
        Weight = weight,
        Action = rule.IsAllow ? PlatformFilterAction.Permit : PlatformFilterAction.Block,
        Sublayer = PlatformSublayer.Own,
        Mapped = mapped,
        RuleName = rule.Name,
        RuleLocation = rule.Location,
        DisplayName = PlatformFilterNames.DecisionPrefix + rule.Name,
        Description = rule.Location,
    };

    private static PlannedFilter Audit(CanonicalRule rule, MappedConditions mapped, ulong weight) => new()
    {
        Kind = PlatformFilterKind.Audit,
        Weight = weight,
        Action = PlatformFilterAction.Permit,
        Sublayer = PlatformSublayer.RpcAudit,
        RawContext = 1,
        Mapped = mapped,
        RuleName = rule.Name,
        RuleLocation = rule.Location,
        DisplayName = PlatformFilterNames.AuditPrefix + rule.Name,
        Description = rule.Location,
    };
}
