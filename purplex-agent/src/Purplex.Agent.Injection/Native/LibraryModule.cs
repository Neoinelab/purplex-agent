using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Injection.Native;

/// <summary>전체 경로의 모듈과 함수 주소를 같은 수명으로 묶는다.</summary>
internal sealed class LibraryModule : SafeHandleZeroOrMinusOneIsInvalid
{
    public LibraryModule(string fullPath)
        : base(true)
    {
        SetHandle(NativeLibrary.Load(fullPath));
    }

    public T Bind<T>(string name) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(handle, name));

    protected override bool ReleaseHandle()
    {
        NativeLibrary.Free(handle);
        return true;
    }
}
