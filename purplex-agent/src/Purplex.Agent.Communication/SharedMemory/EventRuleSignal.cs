using System.Runtime.InteropServices;
using Purplex.Agent.Communication.Native;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Communication.SharedMemory;

/// <summary>변경 알림 이벤트를 켠다. 켜지 못하면 IOException을 던져, 쓰는 쪽이 공개 뒤 경고로 돌려주게 한다.</summary>
internal sealed class EventRuleSignal : IRuleChangeSignal
{
    private readonly KernelObjectHandle _handle;

    public EventRuleSignal(KernelObjectHandle handle)
    {
        _handle = handle;
    }

    public void Notify()
    {
        var added = false;
        _handle.DangerousAddRef(ref added);
        try
        {
            if (!ChannelNativeMethods.SetEvent(_handle.DangerousGetHandle()))
            {
                throw new IOException($"변경 알림을 켜지 못했습니다 (오류 {Marshal.GetLastWin32Error()})");
            }
        }
        finally
        {
            _handle.DangerousRelease();
        }
    }
}
