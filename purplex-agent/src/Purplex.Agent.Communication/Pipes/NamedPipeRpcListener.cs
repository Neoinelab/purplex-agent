using System.IO.Pipes;
using Purplex.Agent.Communication.Native;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>실제 RPC named pipe 인스턴스. 연결 PID는 OS가 알려 주는 값이다.</summary>
public sealed class NamedPipeRpcListener : NamedPipeEventListener, IRpcPipeListener
{
    internal NamedPipeRpcListener(NamedPipeServerStream stream)
        : base(stream)
    {
    }

    public bool TryGetClientProcessId(out uint processId, out int errorCode)
    {
        if (ChannelNativeMethods.GetNamedPipeClientProcessId(Handle, out processId))
        {
            errorCode = 0;
            return true;
        }

        errorCode = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        processId = 0;
        return false;
    }
}
