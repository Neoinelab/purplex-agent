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

    public RuleNormalizationResult Run(ReadOnlySpan<byte> document, RuleKind kind, DateTimeOffset defaultUpdatedAt)
    {
        var validation = _validator.Validate(document, kind);
        if (!validation.Accepted)
        {
            return new RuleNormalizationResult(false, validation.Errors);
        }

        var sidTable = _sids.Resolve(validation.Lookups);
        return _normalizer.Normalize(document, kind, new RuleNormalizationContext(defaultUpdatedAt, sidTable));
    }
}
