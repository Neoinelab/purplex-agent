using System.Runtime.InteropServices;
using System.Text;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>
/// DPAPI(컴퓨터 범위)로 암호화한 토큰 파일을 읽어 푼다(BR-6). 파일 상태를 네 가지 결과로 나누고 값은 로그에 쓰지 않는다.
/// 보조 엔트로피 글자는 쓰는 쪽(`PortalTokenFileWriter`)의 상수 한 곳을 같이 쓴다.
/// </summary>
public sealed class DpapiPortalTokenFile : IPortalTokenFile
{
    private const uint LocalMachineFlag = 0x4;
    private const uint NoUiFlag = 0x1;

    private readonly string _path;

    public DpapiPortalTokenFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
    }

    public PortalTokenFileRead Read()
    {
        byte[] encrypted;
        try
        {
            encrypted = File.ReadAllBytes(_path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return PortalTokenFileRead.Missing();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return PortalTokenFileRead.ReadFailed(exception.GetType().Name);
        }

        return Decrypt(encrypted);
    }

    private static PortalTokenFileRead Decrypt(byte[] encrypted)
    {
        var input = Pin(encrypted, out var inputHandle);
        var salt = Pin(Encoding.UTF8.GetBytes(PortalTokenFileWriter.EntropyText), out var entropyHandle);
        try
        {
            if (!PortalNativeMethods.CryptUnprotectData(ref input, 0, ref salt, 0, 0, LocalMachineFlag | NoUiFlag, out var output))
            {
                return PortalTokenFileRead.DecryptFailed((uint)Marshal.GetLastPInvokeError());
            }

            return PortalTokenFileRead.Decrypted(TakeText(output));
        }
        finally
        {
            inputHandle.Free();
            entropyHandle.Free();
        }
    }

    private static string TakeText(PortalNativeMethods.DataBlob output)
    {
        var bytes = new byte[output.Size];
        try
        {
            Marshal.Copy(output.Data, bytes, 0, output.Size);
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            // 풀린 토큰이 든 메모리는 돌려주기 전에 지운다.
            Array.Clear(bytes);
            if (output.Data != 0)
            {
                Marshal.Copy(new byte[output.Size], 0, output.Data, output.Size);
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
