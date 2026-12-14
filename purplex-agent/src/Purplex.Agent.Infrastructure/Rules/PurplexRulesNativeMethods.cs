using System.Runtime.InteropServices;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>
/// purplex_rules.h 기본 함수의 호출 지점(docs/dev/rules-abi.md). 모듈마다 주소를 따로 얻어,
/// 폴더가 다른 DLL을 한 프로세스에서 섞어 부르지 않게 한다.
/// </summary>
internal sealed unsafe class PurplexRulesNativeMethods
{
    public const int VerdictAccepted = 1;

    /// <summary>경고·요약·조회 목록·정규화 바이트 접근자.</summary>
    public PurplexRulesResultReader Results { get; }

    private readonly delegate* unmanaged[Cdecl]<uint> _abiVersion;
    private readonly delegate* unmanaged[Cdecl]<PurplexRulesInput*, nint*, int> _validate;
    private readonly delegate* unmanaged[Cdecl]<PurplexRulesInput*, nint*, int> _checkEnforceable;
    private readonly delegate* unmanaged[Cdecl]<nint, int> _verdict;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint> _errorCount;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint, byte*> _error;
    private readonly delegate* unmanaged[Cdecl]<nint, void> _free;
    private readonly delegate* unmanaged[Cdecl]<PurplexRulesNormalizeInput*, nint*, int> _normalize;
    private readonly delegate* unmanaged[Cdecl]<PurplexRulesHookInput*, nint*, int> _hookConfigBuild;

    public PurplexRulesNativeMethods(NativeModuleHandle module, string libraryPath)
    {
        try
        {
            var raw = module.DangerousGetHandle();
            _abiVersion = (delegate* unmanaged[Cdecl]<uint>)NativeLibrary.GetExport(raw, "purplex_rules_abi_version");
            _validate = (delegate* unmanaged[Cdecl]<PurplexRulesInput*, nint*, int>)NativeLibrary.GetExport(raw, "purplex_rules_validate");
            _checkEnforceable = (delegate* unmanaged[Cdecl]<PurplexRulesInput*, nint*, int>)NativeLibrary.GetExport(raw, "purplex_rules_check_enforceable");
            _verdict = (delegate* unmanaged[Cdecl]<nint, int>)NativeLibrary.GetExport(raw, "purplex_rules_result_verdict");
            _errorCount = (delegate* unmanaged[Cdecl]<nint, nuint>)NativeLibrary.GetExport(raw, "purplex_rules_result_error_count");
            _error = (delegate* unmanaged[Cdecl]<nint, nuint, byte*>)NativeLibrary.GetExport(raw, "purplex_rules_result_error");
            _free = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(raw, "purplex_rules_result_free");
            _normalize = (delegate* unmanaged[Cdecl]<PurplexRulesNormalizeInput*, nint*, int>)NativeLibrary.GetExport(raw, "purplex_rules_normalize");
            _hookConfigBuild = (delegate* unmanaged[Cdecl]<PurplexRulesHookInput*, nint*, int>)NativeLibrary.GetExport(raw, "purplex_rules_hook_config_build");
            Results = new PurplexRulesResultReader(raw);
        }
        catch (EntryPointNotFoundException ex)
        {
            throw RulesLibraryLoadError.Create(libraryPath, ex);
        }
    }

    public uint AbiVersion() => _abiVersion();

    /// <summary>호출 상태를 돌려준다. 결과 개체는 성공할 때만 만들어지며 호출자가 Free로 해제한다.</summary>
    public int Validate(ReadOnlySpan<byte> document, int expectedKind, out nint result)
    {
        fixed (byte* bytes = document)
        {
            var input = new PurplexRulesInput { Bytes = bytes, Length = (nuint)document.Length, ExpectedKind = expectedKind };
            nint produced = 0;
            var status = _validate(&input, &produced);
            result = produced;
            return status;
        }
    }

    /// <summary>지금 운영에서 받지 않는 규칙까지 거부하는 검증 호출(PRD FR-RULE-07·08).</summary>
    public int CheckEnforceable(ReadOnlySpan<byte> document, int expectedKind, out nint result)
    {
        fixed (byte* bytes = document)
        {
            var input = new PurplexRulesInput { Bytes = bytes, Length = (nuint)document.Length, ExpectedKind = expectedKind };
            nint produced = 0;
            var status = _checkEnforceable(&input, &produced);
            result = produced;
            return status;
        }
    }

    /// <summary>정규화 호출. SID 표 문자열은 호출 동안만 DLL이 읽으므로 끝나면 바로 놓는다.</summary>
    public int Normalize(ReadOnlySpan<byte> document, int expectedKind, RuleNormalizationContext context, out nint result)
    {
        var entries = context.SidTable.ToArray();
        var table = (PurplexRulesSidEntry*)NativeMemory.AllocZeroed((nuint)Math.Max(entries.Length, 1), (nuint)sizeof(PurplexRulesSidEntry));
        try
        {
            for (var index = 0; index < entries.Length; index++)
            {
                table[index] = new PurplexRulesSidEntry
                {
                    Name = (byte*)Marshal.StringToCoTaskMemUTF8(entries[index].Key),
                    Sid = (byte*)Marshal.StringToCoTaskMemUTF8(entries[index].Value),
                };
            }

            fixed (byte* bytes = document)
            {
                var input = new PurplexRulesNormalizeInput
                {
                    Document = new PurplexRulesInput { Bytes = bytes, Length = (nuint)document.Length, ExpectedKind = expectedKind },
                    DefaultUpdatedAt = context.DefaultUpdatedAtUnixSeconds,
                    SidEntries = table,
                    SidEntryCount = (nuint)entries.Length,
                };
                nint produced = 0;
                var status = _normalize(&input, &produced);
                result = produced;
                return status;
            }
        }
        finally
        {
            for (var index = 0; index < entries.Length; index++)
            {
                Marshal.FreeCoTaskMem((nint)table[index].Name);
                Marshal.FreeCoTaskMem((nint)table[index].Sid);
            }

            NativeMemory.Free(table);
        }
    }

    /// <summary>후킹 설정 문서 만들기 호출. 함수 위치는 16개 그대로, 로그 경로는 NUL 종료 UTF-8로 넘긴다.</summary>
    public int BuildHookConfig(ReadOnlySpan<byte> ruleSet, ReadOnlySpan<uint> offsets, ReadOnlySpan<byte> logPathUtf8, out nint result)
    {
        fixed (byte* ruleBytes = ruleSet)
        fixed (uint* offsetValues = offsets)
        fixed (byte* logBytes = logPathUtf8)
        {
            var input = new PurplexRulesHookInput
            {
                RuleSetBytes = ruleBytes,
                RuleSetLength = (nuint)ruleSet.Length,
                LogPath = logBytes,
                Offsets = offsetValues,
            };
            nint produced = 0;
            var status = _hookConfigBuild(&input, &produced);
            result = produced;
            return status;
        }
    }

    public bool IsAccepted(nint result) => _verdict(result) == VerdictAccepted;

    /// <summary>DLL이 만든 UTF-8 오류 문자열을 바꾸지 않고 옮긴다.</summary>
    public IReadOnlyList<string> ReadErrors(nint result)
    {
        var count = (int)_errorCount(result);
        var errors = new List<string>(count);
        for (var index = 0; index < count; index++)
        {
            var text = Marshal.PtrToStringUTF8((nint)_error(result, (nuint)index));
            errors.Add(text ?? string.Empty);
        }

        return errors;
    }

    public void Free(nint result) => _free(result);
}
