using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>DLL이 할당한 결과 개체. DLL과 에이전트의 힙이 달라 반드시 DLL의 해제 함수로만 놓는다.</summary>
internal sealed class RulesResultHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private readonly PurplexRulesNativeMethods _native;

    public RulesResultHandle(PurplexRulesNativeMethods native)
        : base(ownsHandle: true)
    {
        _native = native;
    }

    public void Adopt(nint result) => SetHandle(result);

    public bool IsAccepted() => !IsInvalid && _native.IsAccepted(handle);

    public IReadOnlyList<string> ReadErrors() => IsInvalid ? Array.Empty<string>() : _native.ReadErrors(handle);

    protected override bool ReleaseHandle()
    {
        _native.Free(handle);
        return true;
    }
}
