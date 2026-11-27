using System.Runtime.InteropServices;
using System.Text;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>PORTAL-001 integration 시험의 공통 부분. 설정 값이 true가 아니면 그 케이스를 건너뜀으로 분류하는 예외를 던진다(4.6절).</summary>
internal static class PortalIntegrationSupport
{
    private const string SkipMarker = "[integration-skip] ";

    public static void RequireLoopback() => RequireTrue("portal.mockLoopback");

    public static void RequireDpapi() => RequireTrue("portal.dpapi");

    /// <summary>실제 포털 주소. 비어 있으면 건너뛴다.</summary>
    public static string RealPortalUrl() => IntegrationValues.Require("portal.url");

    /// <summary>비밀 환경 변수 PURPLEX_IT_SECRET_PORTAL_TOKEN의 값. 없으면 건너뛴다. 값은 어디에도 적지 않는다.</summary>
    public static string RealPortalToken()
    {
        var token = Environment.GetEnvironmentVariable("PURPLEX_IT_SECRET_PORTAL_TOKEN");
        return string.IsNullOrEmpty(token) ? throw new InvalidOperationException(SkipMarker + "비밀 값 PURPLEX_IT_SECRET_PORTAL_TOKEN이 없습니다") : token;
    }

    public static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    private static void RequireTrue(string valueName)
    {
        var value = IntegrationValues.Require(valueName);
        if (!string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(SkipMarker + valueName + "가 true가 아닙니다");
        }
    }
}

/// <summary>시험이 DPAPI 파일을 만들 때 쓰는 P/Invoke. 제품 코드의 선언을 빌려 쓰지 않고 시험이 따로 둔다.</summary>
internal static unsafe partial class DpapiTestNative
{
    private const uint UiForbidden = 0x1;
    private const uint LocalMachine = 0x4;

    /// <summary>컴퓨터 범위 DPAPI로 <paramref name="data"/>를 암호화한다.</summary>
    public static byte[] ProtectForMachine(byte[] data, byte[] entropy)
    {
        fixed (byte* dataPointer = data)
        fixed (byte* entropyPointer = entropy)
        {
            var input = new DataBlob { Size = data.Length, Data = dataPointer };
            var salt = new DataBlob { Size = entropy.Length, Data = entropyPointer };
            if (!CryptProtectData(ref input, IntPtr.Zero, ref salt, IntPtr.Zero, IntPtr.Zero, UiForbidden | LocalMachine, out var output))
            {
                throw new InvalidOperationException($"CryptProtectData 실패 (오류 {Marshal.GetLastWin32Error()})");
            }

            try
            {
                return new ReadOnlySpan<byte>(output.Data, output.Size).ToArray();
            }
            finally
            {
                LocalFree((IntPtr)output.Data);
            }
        }
    }

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptProtectData(ref DataBlob input, IntPtr description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr LocalFree(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public byte* Data;
    }
}
