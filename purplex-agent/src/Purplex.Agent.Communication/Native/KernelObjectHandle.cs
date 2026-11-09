using Microsoft.Win32.SafeHandles;

namespace Purplex.Agent.Communication.Native;

/// <summary>이름 있는 커널 객체(파일 매핑, 이벤트)의 핸들. 놓을 때 CloseHandle을 부른다.</summary>
internal sealed class KernelObjectHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public KernelObjectHandle()
        : base(ownsHandle: true)
    {
    }

    public KernelObjectHandle(nint existing)
        : base(ownsHandle: true)
    {
        SetHandle(existing);
    }

    protected override bool ReleaseHandle() => ChannelNativeMethods.CloseHandle(handle);
}
