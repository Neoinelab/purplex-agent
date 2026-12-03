using System.ComponentModel;
using System.Runtime.InteropServices;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>DPAPI로 바이트를 암호화한다(BR-22). 실패 예외에는 입력 값을 싣지 않는다.</summary>
public sealed class DpapiMachineProtector : IMachineDataProtector
{
    private const uint NoUiFlag = 0x1;
    private const uint LocalMachineFlag = 0x4;

    public byte[] Protect(byte[] data, byte[] entropy, SetupProtectionScope scope)
    {
        var input = Pin(data, out var inputHandle);
        var salt = Pin(entropy, out var entropyHandle);
        try
        {
            var flags = scope == SetupProtectionScope.LocalMachine ? NoUiFlag | LocalMachineFlag : NoUiFlag;
            if (!PortalNativeMethods.CryptProtectData(ref input, 0, ref salt, 0, 0, flags, out var output))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            return Take(output);
        }
        finally
        {
            inputHandle.Free();
            entropyHandle.Free();
        }
    }

    private static byte[] Take(PortalNativeMethods.DataBlob output)
    {
        try
        {
            var bytes = new byte[output.Size];
            Marshal.Copy(output.Data, bytes, 0, output.Size);
            return bytes;
        }
        finally
        {
            if (output.Data != 0)
            {
                PortalNativeMethods.LocalFree(output.Data);
            }
        }
    }

    private static PortalNativeMethods.DataBlob Pin(byte[] bytes, out GCHandle handle)
    {
        handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        return new PortalNativeMethods.DataBlob { Size = bytes.Length, Data = handle.AddrOfPinnedObject() };
    }
}
