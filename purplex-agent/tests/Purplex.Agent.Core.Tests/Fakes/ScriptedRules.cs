using System.Text;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 규칙 문서 글자로 결과를 정하는 Fake. 검증, 정규화, 후킹 문서 만들기, SID 조회, 함수 위치를 한 대역이 맡는다.
/// 문서 글자가 "SYNTAX"로 시작하면 문법 오류, "INVALID"는 검증 실패(오류 2개), "BIG"은 후킹 문서 크기 초과,
/// "USER"는 사용자 계정 <see cref="UserName"/>을 쓰는 문서, 그 밖은 정상이다.
/// </summary>
public sealed class ScriptedRules : IRuleDocumentValidator, IRuleNormalizer, ISidResolver, IHookOffsetsSource, IHookConfigBuilder
{
    public const int RuleCountOfGoodDocument = 3;
    public const string UserName = "CORP\\Ghost";
    public const string UserFailure = "rules[0].match.users[0]: 사용자 이름을 SID로 바꾸지 못했습니다 (CORP\\Ghost)";

    public bool OffsetsAvailable { get; set; } = true;

    /// <summary>"USER" 문서의 사용자 계정을 조회한 결과.</summary>
    public SidLookupStatus UserLookup { get; set; } = SidLookupStatus.Resolved;

    /// <summary>값이 있으면 빈 규칙 문서("rules":[])를 검증할 때 라이브러리 오류로 이 문구를 던진다(LDAP-002 BR-22).</summary>
    public string? EmptyDocumentFailure { get; set; }

    public RuleNormalizationContext? LastContext { get; private set; }

    public string? LastLogPath { get; private set; }

    public static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>계약 예시(offsets.tsv)의 값. 실제 후킹 설정 만들기가 받아들이는 값(버전 칸은 1 또는 2 등)이어야 한다.</summary>
    public static HookOffsets Offsets()
    {
        var byName = ContractSamples.ReadText("hook-config/offsets.tsv").Split('\n')
            .Select(line => line.Split('\t'))
            .ToDictionary(parts => parts[0], parts => uint.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        return new HookOffsets(HookOffsets.KeyNames.Select(name => byName[name]).ToList());
    }

    public RuleValidationResult Validate(ReadOnlySpan<byte> document, RuleKind expectedKind)
    {
        var text = Encoding.UTF8.GetString(document);
        if (EmptyDocumentFailure is not null && text.Contains("\"rules\":[]", StringComparison.Ordinal))
        {
            throw new RulesLibraryException(EmptyDocumentFailure);
        }

        if (text.StartsWith("SYNTAX", StringComparison.Ordinal))
        {
            return new RuleValidationResult(false, ["offset 0: 문법 오류"]);
        }

        if (text.StartsWith("INVALID", StringComparison.Ordinal))
        {
            return new RuleValidationResult(false, ["rules[0]: 오류 하나", "rules[1]: 오류 둘"]);
        }

        return new RuleValidationResult(true, [])
        {
            Summary = new RuleSummary(RuleKind.LdapRuleSet, null, RuleCountOfGoodDocument),
            Lookups = text.StartsWith("USER", StringComparison.Ordinal)
                ? [new RuleLookup(RuleLookupKind.UserName, UserName)]
                : [new RuleLookup(RuleLookupKind.AccountName, "CORP\\Group")],
        };
    }

    public RuleNormalizationResult Normalize(ReadOnlySpan<byte> document, RuleKind expectedKind, RuleNormalizationContext context)
    {
        LastContext = context;
        var text = Encoding.UTF8.GetString(document);
        if (text.StartsWith("USER", StringComparison.Ordinal) && !context.SidTable.ContainsKey(UserName))
        {
            return new RuleNormalizationResult(false, [UserFailure]);
        }

        var canonical = Encoding.UTF8.GetBytes($"CANON[{text}]@{context.DefaultUpdatedAtUnixSeconds}");
        return new RuleNormalizationResult(true, [])
        {
            Summary = new RuleSummary(RuleKind.LdapRuleSet, null, RuleCountOfGoodDocument),
            CanonicalBytes = canonical,
            Hash = Fnv(canonical),
        };
    }

    public SidLookupResult Resolve(RuleLookup lookup) =>
        lookup.Kind == RuleLookupKind.UserName && UserLookup != SidLookupStatus.Resolved
            ? new SidLookupResult(UserLookup, null)
            : new SidLookupResult(SidLookupStatus.Resolved, "S-1-5-21-1-2-3-500");

    public HookOffsets? Find() => OffsetsAvailable ? Offsets() : null;

    public HookConfigResult Build(ReadOnlySpan<byte> ruleSet, HookOffsets offsets, string logPath)
    {
        LastLogPath = logPath;
        var text = Encoding.UTF8.GetString(ruleSet);
        if (text.Contains("[BIG", StringComparison.Ordinal))
        {
            return new HookConfigResult(false, ["후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)"]);
        }

        var document = Encoding.UTF8.GetBytes($"HOOK{{{text}|{logPath}}}");
        return new HookConfigResult(true, []) { Document = document, Hash = Fnv(document), Kind = 4 };
    }

    public static ulong Fnv(ReadOnlySpan<byte> bytes)
    {
        var hash = 0xcbf29ce484222325UL;
        foreach (var value in bytes)
        {
            hash = (hash ^ value) * 0x100000001b3UL;
        }

        return hash;
    }

    public static string HashText(ulong hash) => hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
}
