using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>Core의 규칙 검증·정규화 포트를 purplex-rules.dll로 구현한다. DLL은 지정한 폴더에서만, 처음 쓸 때 불러온다.</summary>
public sealed class NativeRuleDocumentValidator : IRuleDocumentValidator, IRuleNormalizer, IDisposable
{
    private readonly NativeRulesLibrary _library;
    private readonly bool _rejectBannedRules;

    /// <summary>
    /// <paramref name="rejectBannedRules"/>는 지금 운영에서 받지 않는 규칙(allow, 조건 없는 block)을
    /// 거부할지다(PRD FR-RULE-07·08). 운영 조립은 기본값(거부)을 쓰고, 판정·정규화 로직을 시험하는
    /// 테스트만 끈다. allow 를 다시 열 때는 여기가 아니라 purplex-rules 의 check_enforceable_rules 를 고친다.
    /// </summary>
    public NativeRuleDocumentValidator(string libraryDirectory, bool rejectBannedRules = true)
    {
        _library = new NativeRulesLibrary(libraryDirectory);
        _rejectBannedRules = rejectBannedRules;
    }

    /// <summary>DLL이 알리는 ABI 버전. 일치 여부는 확인하지 않는다(Validate가 확인).</summary>
    public uint ReadAbiVersion()
    {
        using var lease = _library.Lease();
        return lease.Native.AbiVersion();
    }

    public RuleValidationResult Validate(ReadOnlySpan<byte> document, RuleKind expectedKind)
    {
        // 결과 핸들이 먼저 놓여야(DLL의 해제 함수 호출) 하므로 모듈 참조는 그보다 먼저 잡는다.
        using var lease = _library.Lease();
        _library.VerifyAbiOnce(lease.Native);
        using var result = new RulesResultHandle(lease.Native);

        var status = lease.Native.Validate(document, (int)expectedKind, out var produced);
        result.Adopt(produced);
        RulesCallStatus.EnsureOk(status);

        var accepted = result.IsAccepted();
        if (accepted && _rejectBannedRules && BannedRuleErrors(lease.Native, document, expectedKind) is { } banned)
        {
            return new RuleValidationResult(false, banned);
        }

        return new RuleValidationResult(accepted, result.ReadErrors())
        {
            Warnings = accepted ? result.ReadWarnings() : [],
            Summary = accepted ? result.ReadSummary() : RuleSummary.Empty,
            Lookups = accepted ? result.ReadLookups() : [],
        };
    }

    /// <summary>문서를 정규화한다. 거부면 정규화 바이트는 비고 해시는 0이다.</summary>
    public RuleNormalizationResult Normalize(ReadOnlySpan<byte> document, RuleKind expectedKind, RuleNormalizationContext context)
    {
        using var lease = _library.Lease();
        _library.VerifyAbiOnce(lease.Native);
        using var result = new RulesResultHandle(lease.Native);

        var status = lease.Native.Normalize(document, (int)expectedKind, context, out var produced);
        result.Adopt(produced);
        RulesCallStatus.EnsureOk(status);

        if (!result.IsAccepted())
        {
            return new RuleNormalizationResult(false, result.ReadErrors());
        }

        if (_rejectBannedRules && BannedRuleErrors(lease.Native, document, expectedKind) is { } banned)
        {
            return new RuleNormalizationResult(false, banned);
        }

        return new RuleNormalizationResult(true, result.ReadErrors())
        {
            Warnings = result.ReadWarnings(),
            Summary = result.ReadNormalizedSummary(),
            Lookups = result.ReadLookups(),
            CanonicalBytes = result.ReadCanonical(),
            Hash = result.ReadHash(),
        };
    }

    public void Dispose() => _library.Dispose();

    // 받지 않는 규칙이 없으면 null 이다. 호출자가 잡은 모듈 참조 안에서 부른다.
    private static IReadOnlyList<string>? BannedRuleErrors(PurplexRulesNativeMethods native, ReadOnlySpan<byte> document, RuleKind expectedKind)
    {
        using var result = new RulesResultHandle(native);
        var status = native.CheckEnforceable(document, (int)expectedKind, out var produced);
        result.Adopt(produced);
        RulesCallStatus.EnsureOk(status);
        return result.IsAccepted() ? null : result.ReadErrors();
    }
}
