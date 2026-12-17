namespace Purplex.Agent.Core.Rules;

/// <summary>검증, SID 조회, 정규화를 순서대로 한다(BR-23의 1~3). 판정은 하지 않고 각 포트의 결과를 잇기만 한다.</summary>
public sealed class RuleNormalizationPipeline
{
    private readonly IRuleDocumentValidator _validator;
    private readonly IRuleNormalizer _normalizer;
    private readonly ISidResolver _sids;

    public RuleNormalizationPipeline(IRuleDocumentValidator validator, IRuleNormalizer normalizer, ISidResolver sids)
    {
        _validator = validator;
        _normalizer = normalizer;
        _sids = sids;
    }

    /// <summary>같은 검증·정규화에 조회만 바꾼 것. 상태를 남기면 안 되는 정규화에 쓴다(AGT-002 BR-21).</summary>
    public RuleNormalizationPipeline Using(ISidResolver sids) => new(_validator, _normalizer, sids);

    public RuleNormalizationResult Run(ReadOnlySpan<byte> document, RuleKind kind, DateTimeOffset defaultUpdatedAt)
    {
        var validation = _validator.Validate(document, kind);
        if (!validation.Accepted)
        {
            return new RuleNormalizationResult(false, validation.Errors);
        }

        var sidTable = Resolve(validation.Lookups, out var failures);
        var normalized = _normalizer.Normalize(document, kind, new RuleNormalizationContext(defaultUpdatedAt, sidTable));
        return normalized with
        {
            Lookups = validation.Lookups, SidTable = sidTable,
            UserSidFailure = failures.Count > 0,
            UserSidNameNotFound = failures.Count > 0 && failures.Values.All(status => status == SidLookupStatus.NameNotFound),
            Errors = normalized.Errors.Select(error => Explain(error, failures)).ToArray(),
        };
    }

    // 풀지 못한 이름은 표에서 뺀다(BR-64). 대소문자만 다른 이름은 한 번만 묻는다(AGT-002 BR-3, BR-21).
    private Dictionary<string, string> Resolve(IReadOnlyList<RuleLookup> lookups, out Dictionary<string, SidLookupStatus> failures)
    {
        failures = new Dictionary<string, SidLookupStatus>(StringComparer.OrdinalIgnoreCase);
        var answers = new Dictionary<(RuleLookupKind Kind, string Name), SidLookupResult>();
        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var lookup in lookups)
        {
            var key = (lookup.Kind, lookup.Value.ToUpperInvariant());
            if (!answers.TryGetValue(key, out var answer))
            {
                answers[key] = answer = _sids.Resolve(lookup);
            }

            if (answer.Sid is { } sid)
            {
                table[lookup.Value] = sid;
            }
        }

        // 같은 이름이 그룹과 사용자 양쪽에 있어도 그룹의 이전 SID가 사용자 실패를 숨기지 않는다.
        foreach (var lookup in lookups.Where(item => item.Kind == RuleLookupKind.UserName))
        {
            var answer = answers[(lookup.Kind, lookup.Value.ToUpperInvariant())];
            if (answer.Sid is null)
            {
                table.Remove(lookup.Value);
                failures[lookup.Value] = answers[(lookup.Kind, lookup.Value.ToUpperInvariant())].Status;
            }
            else
            {
                table[lookup.Value] = answer.Sid;
            }
        }

        return table;
    }

    private static string Explain(string error, Dictionary<string, SidLookupStatus> failures)
    {
        var failed = failures.FirstOrDefault(item => error.EndsWith("(" + item.Key + ")", StringComparison.OrdinalIgnoreCase));
        return failed.Key is null ? error : error + (failed.Value == SidLookupStatus.NameNotFound
            ? " (계정을 찾지 못했습니다)" : " (계정 조회에 실패했습니다)");
    }
}
