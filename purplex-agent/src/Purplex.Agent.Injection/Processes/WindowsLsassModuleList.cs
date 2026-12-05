using System.Runtime.InteropServices;
using Purplex.Agent.Core.Uninstall;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>
/// LSASS가 올린 모듈의 전체 경로를 읽기 권한으로만 읽는다(INS-003 BR-19·BR-24).
/// 이름만 같은 다른 프로세스를 보지 않도록 System32의 이미지인지 확인한다.
/// </summary>
public sealed class WindowsLsassModuleList : ILsassModuleList
{
    private const int NotFound = 1168;

    private readonly string _imageName;

    /// <param name="imageName">대상 이미지 파일 이름. 대상 이름은 운영 조립만 정한다(LDAP-002 BR-4).</param>
    public WindowsLsassModuleList(string imageName)
    {
        _imageName = imageName;
    }

    public LsassModulePaths Read()
    {
        var (entries, errorCode) = ProcessQueries.Enumerate(CancellationToken.None);
        if (entries is null)
        {
            return Failed(errorCode);
        }

        var expected = Path.Combine(Environment.SystemDirectory, _imageName);
        var lastError = NotFound;
        foreach (var (id, name) in entries)
        {
            if (!string.Equals(name, _imageName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            using var limited = ProcessNativeMethods.OpenProcess(ProcessQueries.QueryLimited, false, id);
            if (limited.IsInvalid)
            {
                lastError = Marshal.GetLastWin32Error();
                continue;
            }

            if (string.Equals(ProcessQueries.ReadImagePath(limited), expected, StringComparison.OrdinalIgnoreCase))
            {
                return ModulesOf(id);
            }
        }

        return Failed(lastError);
    }

    private static LsassModulePaths ModulesOf(int processId)
    {
        using var readable = ProcessNativeMethods.OpenProcess(ProcessQueries.QueryAndRead, false, processId);
        if (readable.IsInvalid)
        {
            return Failed(Marshal.GetLastWin32Error());
        }

        var (paths, errorCode) = ProcessModulePaths.Read(readable);
        return paths is null ? Failed(errorCode) : new LsassModulePaths(paths, 0);
    }

    private static LsassModulePaths Failed(int errorCode) => new(null, unchecked((uint)errorCode));
}
