using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>Core의 규칙 검증 포트를 purplex-rules.dll로 구현한다. DLL은 지정한 폴더에서만, 처음 쓸 때 불러온다.</summary>
public sealed class NativeRuleDocumentValidator : IRuleDocumentValidator, IDisposable
{
    private const string LibraryFileName = "purplex-rules.dll";

    private readonly string _libraryPath;
    private readonly object _gate = new();
    private NativeModuleHandle? _module;
    private PurplexRulesNativeMethods? _native;
    private volatile bool _abiVerified;
    private bool _disposed;

    public NativeRuleDocumentValidator(string libraryDirectory)
    {
        _libraryPath = Path.Combine(libraryDirectory, LibraryFileName);
    }

    /// <summary>DLL이 알리는 ABI 버전. 일치 여부는 확인하지 않는다(Validate가 확인).</summary>
    public uint ReadAbiVersion()
    {
        using var lease = Lease();
        return lease.Native.AbiVersion();
    }

    public RuleValidationResult Validate(ReadOnlySpan<byte> document, RuleKind expectedKind)
    {
        // 결과 핸들이 먼저 놓여야(DLL의 해제 함수 호출) 하므로 모듈 참조는 그보다 먼저 잡는다.
        using var lease = Lease();
        VerifyAbiOnce(lease.Native);
        using var result = new RulesResultHandle(lease.Native);

        var status = lease.Native.Validate(document, (int)expectedKind, out var produced);
        result.Adopt(produced);
        RulesCallStatus.EnsureOk(status);

        var accepted = result.IsAccepted();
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
        using var lease = Lease();
        VerifyAbiOnce(lease.Native);
        using var result = new RulesResultHandle(lease.Native);

        var status = lease.Native.Normalize(document, (int)expectedKind, context, out var produced);
        result.Adopt(produced);
        RulesCallStatus.EnsureOk(status);

        if (!result.IsAccepted())
        {
            return new RuleNormalizationResult(false, result.ReadErrors());
        }

        return new RuleNormalizationResult(true, result.ReadErrors())
        {
            Warnings = result.ReadWarnings(),
            Summary = result.ReadSummary(),
            Lookups = result.ReadLookups(),
            CanonicalBytes = result.ReadCanonical(),
            Hash = result.ReadHash(),
        };
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _module?.Dispose();
            _module = null;
            _native = null;
        }
    }

    private void VerifyAbiOnce(PurplexRulesNativeMethods native)
    {
        if (_abiVerified)
        {
            return;
        }

        RulesAbi.Verify(native.AbiVersion());
        _abiVerified = true;
    }

    private NativeModuleLease Lease()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_module is null || _native is null)
            {
                var module = NativeModuleHandle.Load(_libraryPath);
                try
                {
                    _native = new PurplexRulesNativeMethods(module, _libraryPath);
                }
                catch (RulesLibraryException)
                {
                    module.Dispose();
                    throw;
                }

                _module = module;
            }

            return NativeModuleLease.Acquire(_module, _native);
        }
    }
}
