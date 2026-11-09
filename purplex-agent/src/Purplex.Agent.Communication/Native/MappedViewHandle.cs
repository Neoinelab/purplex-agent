using System.Runtime.InteropServices;

namespace Purplex.Agent.Communication.Native;

/// <summary>
/// 매핑한 메모리 보기. <see cref="SafeBuffer"/>를 쓰는 이유는 범위 검사와 해제 중 접근 막기(참조 수)를 직접 만들지 않으려는 것이다.
/// </summary>
internal sealed class MappedViewHandle : SafeBuffer
{
    public MappedViewHandle(nint address, ulong length)
        : base(ownsHandle: true)
    {
        SetHandle(address);
        Initialize(length);
    }

    protected override bool ReleaseHandle() => ChannelNativeMethods.UnmapViewOfFile(handle);
}
