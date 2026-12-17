using System.Globalization;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Hook;

/// <summary>규칙 파일 바이트를 후킹 설정 문서로 바꾼다(BR-23). 어느 단계든 실패하면 문서를 만들지 않는다(BR-24).</summary>
public sealed class HookDocumentFactory
{
    public const string OffsetsFailure = "함수 위치를 구하지 못했습니다";
    public const string LogFileName = "ldap-hook.log";

    private readonly RuleNormalizationPipeline _pipeline;
    private readonly IHookConfigBuilder _builder;
    private readonly HookDocumentOptions _options;

    public HookDocumentFactory(RuleNormalizationPipeline pipeline, IHookConfigBuilder builder, HookDocumentOptions options)
    {
        _pipeline = pipeline;
        _builder = builder;
        _options = options;
    }

    public HookDocumentOutcome Create(RuleFileContent file)
    {
        var generation = _options.UserSids?.Begin();
        var result = Create(_pipeline, file);
        _options.UserSids?.Complete(generation!.Value, file, result);
        return result;
    }

    /// <summary>조회만 바꿔 만든다. 내보내지 않는 검증은 <see cref="GroupSidMemory.Peek"/>를 넘긴다(AGT-002 BR-21).</summary>
    public HookDocumentOutcome CreateWith(RuleFileContent file, ISidResolver sids) => Create(_pipeline.Using(sids), file);

    private static string HashText(ulong hash) => hash.ToString("x16", CultureInfo.InvariantCulture);

    private static GroupSidUse GroupsOf(RuleFileContent file, RuleNormalizationResult normalized)
    {
        var sids = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var lookup in normalized.Lookups.Where(lookup => lookup.Kind is RuleLookupKind.AccountName or RuleLookupKind.UserName))
        {
            sids[lookup.Value] = normalized.SidTable.GetValueOrDefault(lookup.Value) ?? sids.GetValueOrDefault(lookup.Value);
        }

        return new GroupSidUse(file, sids)
        {
            Users = normalized.Lookups.Where(item => item.Kind == RuleLookupKind.UserName)
                .Select(item => item.Value).ToHashSet(StringComparer.OrdinalIgnoreCase),
        };
    }

    private HookDocumentOutcome Create(RuleNormalizationPipeline pipeline, RuleFileContent file)
    {
        try
        {
            return CreateChecked(pipeline, file);
        }
        catch (RulesLibraryException exception)
        {
            return HookDocumentOutcome.Failure([exception.Message]);
        }
    }

    private HookDocumentOutcome CreateChecked(RuleNormalizationPipeline pipeline, RuleFileContent file)
    {
        var normalized = pipeline.Run(file.Bytes.Span, RuleKind.LdapRuleSet, file.Modified);
        if (!normalized.Accepted)
        {
            return HookDocumentOutcome.Failure(normalized.Errors) with
            {
                UserSidFailure = normalized.UserSidFailure,
                UserSidNameNotFound = normalized.UserSidNameNotFound,
            };
        }

        // 규칙 오류를 먼저 알려야 함수 위치가 없어도 운영자가 파일 문제를 고칠 수 있다(BR-23, BR-55).
        var offsets = _options.Offsets.Find();
        if (offsets is null)
        {
            return HookDocumentOutcome.Failure([OffsetsFailure]) with { OffsetsUnavailable = true };
        }

        var logPath = Path.Combine(_options.ProgramDataDirectory, LogFileName);
        var built = _builder.Build(normalized.CanonicalBytes.Span, offsets, logPath);
        if (!built.Succeeded)
        {
            return HookDocumentOutcome.Failure(built.Errors);
        }

        var document = new HookDocument(built.Document, HashText(built.Hash), HashText(normalized.Hash), normalized.Summary.RuleCount)
        {
            Version = normalized.Summary.Version,
            UpdatedAt = normalized.Summary.UpdatedAt,
            Groups = GroupsOf(file, normalized),
        };
        return new HookDocumentOutcome(document, []);
    }
}
