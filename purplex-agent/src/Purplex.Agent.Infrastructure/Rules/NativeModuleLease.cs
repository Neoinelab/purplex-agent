namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>네이티브 호출 동안 모듈 참조 수를 잡아 둔다. 다른 스레드가 Dispose해도 호출이 끝나야 DLL이 내려간다.</summary>
internal readonly struct NativeModuleLease : IDisposable
{
    private readonly NativeModuleHandle _module;

    private NativeModuleLease(NativeModuleHandle module, PurplexRulesNativeMethods native)
    {
        _module = module;
        Native = native;
    }

    public PurplexRulesNativeMethods Native { get; }

    /// <summary>이미 내려간 모듈이면 ObjectDisposedException.</summary>
    public static NativeModuleLease Acquire(NativeModuleHandle module, PurplexRulesNativeMethods native)
    {
        var added = false;
        module.DangerousAddRef(ref added);
        return new NativeModuleLease(module, native);
    }

    public void Dispose() => _module.DangerousRelease();
}
