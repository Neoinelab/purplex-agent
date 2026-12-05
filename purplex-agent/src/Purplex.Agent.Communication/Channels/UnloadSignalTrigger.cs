using System.Runtime.InteropServices;
using Purplex.Agent.Communication.Native;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Communication.Channels;

/// <summary>
/// LDAP DLL 빼기 신호의 켜는 쪽(INS-003 BR-22). 이미 있는 이벤트를 열어 켜기만 한다.
/// 새로 만들면 듣는 DLL이 없는데도 성공으로 보이고, 켜진 채 남은 객체를 다음 설치가 만난다.
/// </summary>
public sealed class UnloadSignalTrigger : IUnloadTrigger
{
    private const uint ModifyStateAccess = 0x0002;

    private readonly string _name;

    public UnloadSignalTrigger(string name)
    {
        _name = name;
    }

    public uint OpenAndSet()
    {
        var opened = ChannelNativeMethods.OpenEventW(ModifyStateAccess, false, _name);
        if (opened == 0)
        {
            return (uint)Marshal.GetLastWin32Error();
        }

        using var handle = new KernelObjectHandle(opened);
        return ChannelNativeMethods.SetEvent(handle.DangerousGetHandle()) ? 0 : (uint)Marshal.GetLastWin32Error();
    }
}
