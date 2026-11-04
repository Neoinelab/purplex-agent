using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>불러온 purplex-rules.dll 모듈. 놓을 때 모듈을 내린다.</summary>
internal sealed class NativeModuleHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    internal NativeModuleHandle()
        : base(ownsHandle: true)
    {
    }

    /// <summary>전체 경로로만 불러온다. 이름만 주면 OS가 PATH·현재 폴더까지 찾아 DLL 심기에 노출되기 때문이다.</summary>
    public static NativeModuleHandle Load(string fullPath)
    {
        try
        {
            var module = new NativeModuleHandle();
            module.SetHandle(NativeLibrary.Load(fullPath));
            return module;
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or FileNotFoundException)
        {
            throw new RulesLibraryException($"purplex-rules.dll을 불러올 수 없습니다: {fullPath} ({ex.Message})", ex);
        }
    }

    protected override bool ReleaseHandle()
    {
        NativeLibrary.Free(handle);
        return true;
    }
}
