using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>
/// purplex-rules.dll 한 벌을 처음 쓸 때 불러오고 ABI를 한 번 확인한다. 검증기와 후킹 문서 만들기가 같은 불러오기 규칙을 쓰도록 한 곳에 둔다.
/// </summary>
internal sealed class NativeRulesLibrary : IDisposable
{
    private const string LibraryFileName = "purplex-rules.dll";

    private readonly string _libraryPath;
    private readonly object _gate = new();
    private NativeModuleHandle? _module;
    private PurplexRulesNativeMethods? _native;
    private volatile bool _abiVerified;
    private bool _disposed;

    public NativeRulesLibrary(string libraryDirectory)
    {
        _libraryPath = Path.Combine(libraryDirectory, LibraryFileName);
    }

    /// <summary>모듈 참조 수를 잡은 채로 돌려준다. 호출이 끝나면 Dispose로 놓는다.</summary>
    public NativeModuleLease Lease()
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

    public void VerifyAbiOnce(PurplexRulesNativeMethods native)
    {
        if (_abiVerified)
        {
            return;
        }

        RulesAbi.Verify(native.AbiVersion());
        _abiVerified = true;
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
}
