using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Injection.Native;

namespace Purplex.Agent.Injection.Processes;

/// <summary>열린 프로세스 핸들에서 시각과 토큰 속성을 읽는다.</summary>
internal static class ProcessIdentityQueries
{
    private const uint TokenQuery = 0x0008;

    public static long? ReadCreationTime(SafeProcessHandle process)
    {
        if (!ProbeNativeMethods.GetExitCodeProcess(process, out var code) || code != 259)
        {
            return null;
        }

        return ProcessIdentityNativeMethods.GetProcessTimes(process, out var creation, out var exited, out _, out _) && exited == 0
            ? creation : null;
    }

    public static bool? ReadRuleAccess(SafeProcessHandle process)
    {
        if (!ProcessIdentityNativeMethods.OpenProcessToken(process, TokenQuery, out var token))
        {
            token.Dispose();
            return null;
        }

        using (token)
        {
            var user = Inspect(token, 1, ReadUserSid);
            var groups = Inspect(token, 2, ReadGroups);
            return ProcessRuleAccess.Classify(user, groups);
        }
    }

    private static T? Inspect<T>(SafeAccessTokenHandle token, int kind, Func<nint, T> read) where T : class
    {
        ProcessIdentityNativeMethods.GetTokenInformation(token, kind, 0, 0, out var size);
        if (size <= 0)
        {
            return null;
        }

        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            return ProcessIdentityNativeMethods.GetTokenInformation(token, kind, buffer, size, out _)
                ? read(buffer) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static string ReadUserSid(nint buffer) => new SecurityIdentifier(Marshal.ReadIntPtr(buffer)).Value;

    private static IReadOnlyList<ProcessTokenGroup> ReadGroups(nint buffer)
    {
        var groups = new List<ProcessTokenGroup>();
        var count = checked((uint)Marshal.ReadInt32(buffer));
        var offset = Marshal.OffsetOf<TokenGroupsRaw>(nameof(TokenGroupsRaw.First)).ToInt32();
        var stride = Marshal.SizeOf<TokenGroupRaw>();
        for (uint index = 0; index < count; index++)
        {
            var group = Marshal.PtrToStructure<TokenGroupRaw>(buffer + checked(offset + ((int)index * stride)));
            groups.Add(new ProcessTokenGroup(new SecurityIdentifier(group.Sid).Value, group.Attributes));
        }

        return groups;
    }
}
