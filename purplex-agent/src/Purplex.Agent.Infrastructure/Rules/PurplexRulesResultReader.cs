using System.Globalization;
using System.Runtime.InteropServices;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>결과 개체의 접근자 호출 지점(RULE-001 4.1). 문자열은 DLL이 만든 UTF-8을 바꾸지 않고 옮긴다.</summary>
internal sealed unsafe class PurplexRulesResultReader
{
    private readonly delegate* unmanaged[Cdecl]<nint, nuint> _warningCount;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint, byte*> _warning;
    private readonly delegate* unmanaged[Cdecl]<nint, int> _kind;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*> _version;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*> _updatedAt;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint> _ruleCount;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint> _lookupCount;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint, byte*> _lookupName;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint, int> _lookupKind;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*> _canonicalBytes;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint> _canonicalLength;
    private readonly delegate* unmanaged[Cdecl]<nint, ulong> _hash;

    public PurplexRulesResultReader(nint module)
    {
        _warningCount = (delegate* unmanaged[Cdecl]<nint, nuint>)Export(module, "purplex_rules_result_warning_count");
        _warning = (delegate* unmanaged[Cdecl]<nint, nuint, byte*>)Export(module, "purplex_rules_result_warning");
        _kind = (delegate* unmanaged[Cdecl]<nint, int>)Export(module, "purplex_rules_result_kind");
        _version = (delegate* unmanaged[Cdecl]<nint, byte*>)Export(module, "purplex_rules_result_version");
        _updatedAt = (delegate* unmanaged[Cdecl]<nint, byte*>)Export(module, "purplex_rules_result_updated_at");
        _ruleCount = (delegate* unmanaged[Cdecl]<nint, nuint>)Export(module, "purplex_rules_result_rule_count");
        _lookupCount = (delegate* unmanaged[Cdecl]<nint, nuint>)Export(module, "purplex_rules_result_lookup_count");
        _lookupName = (delegate* unmanaged[Cdecl]<nint, nuint, byte*>)Export(module, "purplex_rules_result_lookup_name");
        _lookupKind = (delegate* unmanaged[Cdecl]<nint, nuint, int>)Export(module, "purplex_rules_result_lookup_kind");
        _canonicalBytes = (delegate* unmanaged[Cdecl]<nint, byte*>)Export(module, "purplex_rules_result_canonical_bytes");
        _canonicalLength = (delegate* unmanaged[Cdecl]<nint, nuint>)Export(module, "purplex_rules_result_canonical_length");
        _hash = (delegate* unmanaged[Cdecl]<nint, ulong>)Export(module, "purplex_rules_result_hash");
    }

    public IReadOnlyList<string> ReadWarnings(nint result)
    {
        var count = (int)_warningCount(result);
        var warnings = new List<string>(count);
        for (var index = 0; index < count; index++)
        {
            warnings.Add(Marshal.PtrToStringUTF8((nint)_warning(result, (nuint)index)) ?? string.Empty);
        }

        return warnings;
    }

    public RuleSummary ReadSummary(nint result) =>
        new((RuleKind)_kind(result), Marshal.PtrToStringUTF8((nint)_version(result)), (int)_ruleCount(result));

    /// <summary>
    /// 정규화 결과의 요약. updatedAt은 DLL이 준 ISO 8601 글자를 해석한 값이다. 규칙 문서를 C#에서 다시 읽지 않는다(BR-99).
    /// 검증 결과의 요약에는 싣지 않는다. 검증은 문서 머리말만 보여 주는 용도라서다.
    /// </summary>
    public RuleSummary ReadNormalizedSummary(nint result) =>
        ReadSummary(result) with { UpdatedAt = ParseUpdatedAt(Marshal.PtrToStringUTF8((nint)_updatedAt(result))) };

    public IReadOnlyList<RuleLookup> ReadLookups(nint result)
    {
        var count = (int)_lookupCount(result);
        var lookups = new List<RuleLookup>(count);
        for (var index = 0; index < count; index++)
        {
            var name = Marshal.PtrToStringUTF8((nint)_lookupName(result, (nuint)index)) ?? string.Empty;
            lookups.Add(new RuleLookup((RuleLookupKind)_lookupKind(result, (nuint)index), name));
        }

        return lookups;
    }

    /// <summary>DLL 메모리를 관리 배열로 복사한다. 결과 해제 뒤에도 쓸 수 있어야 하기 때문이다.</summary>
    public byte[] ReadCanonical(nint result)
    {
        var length = (int)_canonicalLength(result);
        var bytes = new byte[length];
        if (length > 0)
        {
            new ReadOnlySpan<byte>(_canonicalBytes(result), length).CopyTo(bytes);
        }

        return bytes;
    }

    public ulong ReadHash(nint result) => _hash(result);

    private static DateTimeOffset? ParseUpdatedAt(string? text) =>
        text is not null
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : null;

    /// <summary>내보내기가 없으면 EntryPointNotFoundException을 그대로 올려 호출자가 한 문구로 감싼다.</summary>
    private static void* Export(nint module, string name) => (void*)NativeLibrary.GetExport(module, name);
}
