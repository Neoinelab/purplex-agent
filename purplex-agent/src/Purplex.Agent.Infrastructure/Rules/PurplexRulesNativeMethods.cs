using System.Runtime.InteropServices;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>
/// purplex_rules.h 함수 6개의 호출 지점(docs/dev/rules-abi.md). 모듈마다 주소를 따로 얻어,
/// 폴더가 다른 DLL을 한 프로세스에서 섞어 부르지 않게 한다.
/// </summary>
internal sealed unsafe class PurplexRulesNativeMethods
{
    public const int VerdictAccepted = 1;

    private readonly delegate* unmanaged[Cdecl]<uint> _abiVersion;
    private readonly delegate* unmanaged[Cdecl]<PurplexRulesInput*, nint*, int> _validate;
    private readonly delegate* unmanaged[Cdecl]<nint, int> _verdict;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint> _errorCount;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint, byte*> _error;
    private readonly delegate* unmanaged[Cdecl]<nint, void> _free;

    public PurplexRulesNativeMethods(NativeModuleHandle module, string libraryPath)
    {
        try
        {
            var raw = module.DangerousGetHandle();
            _abiVersion = (delegate* unmanaged[Cdecl]<uint>)NativeLibrary.GetExport(raw, "purplex_rules_abi_version");
            _validate = (delegate* unmanaged[Cdecl]<PurplexRulesInput*, nint*, int>)NativeLibrary.GetExport(raw, "purplex_rules_validate");
            _verdict = (delegate* unmanaged[Cdecl]<nint, int>)NativeLibrary.GetExport(raw, "purplex_rules_result_verdict");
            _errorCount = (delegate* unmanaged[Cdecl]<nint, nuint>)NativeLibrary.GetExport(raw, "purplex_rules_result_error_count");
            _error = (delegate* unmanaged[Cdecl]<nint, nuint, byte*>)NativeLibrary.GetExport(raw, "purplex_rules_result_error");
            _free = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(raw, "purplex_rules_result_free");
        }
        catch (EntryPointNotFoundException ex)
        {
            throw new RulesLibraryException($"purplex-rules.dll을 불러올 수 없습니다: {libraryPath} ({ex.Message})", ex);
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
