using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// Core가 직접 부르면 안 되는 I/O·OS 조회 API(HAR-001 BR-16 표). 목록을 줄이거나 예외를 늘리는 것은 스펙 변경이다(BR-18).
/// </summary>
internal static class IoApiCatalog
{
    private static readonly HashSet<string> WholeTypes = new(StringComparer.Ordinal)
    {
        "System.IO.File", "System.IO.FileInfo", "System.IO.Directory", "System.IO.DirectoryInfo",
        "System.IO.FileSystemInfo", "System.IO.FileStream", "System.IO.FileSystemWatcher", "System.IO.DriveInfo",
        "System.IO.RandomAccess", "System.Net.Dns", "System.Net.WebRequest", "System.Net.WebClient",
        "System.Diagnostics.Process", "System.Diagnostics.ProcessStartInfo", "Microsoft.Win32.Registry",
        "Microsoft.Win32.RegistryKey", "System.Console", "System.Environment",
        "System.Runtime.InteropServices.NativeLibrary",
    };

    private static readonly string[] WholeNamespaces =
    [
        "System.IO.Pipes", "System.IO.MemoryMappedFiles", "System.Net.Http", "System.Net.Sockets",
        "System.Net.WebSockets", "System.Net.NetworkInformation", "System.Net.Security", "System.Net.Quic",
    ];

    private static readonly HashSet<string> ClockMembers = new(StringComparer.Ordinal)
    {
        "System.DateTime::get_Now", "System.DateTime::get_UtcNow", "System.DateTime::get_Today",
        "System.DateTimeOffset::get_Now", "System.DateTimeOffset::get_UtcNow", "System.TimeProvider::get_System",
    };

    private static readonly HashSet<string> PathTakingStreams = new(StringComparer.Ordinal)
    {
        "System.IO.StreamReader", "System.IO.StreamWriter",
    };

    /// <summary>금지 대상이면 <c>&lt;선언 형식&gt;::&lt;멤버&gt;</c>, 아니면 null.</summary>
    public static string? Describe(MemberInfo member)
    {
        if (member is Type type)
        {
            var plain = Unwrap(type);
            return IsWholeType(plain) ? $"{TypeNames.Of(plain)}::(type)" : null;
        }

        if (member.DeclaringType is not { } owner)
        {
            return null;
        }

        var target = $"{TypeNames.Of(owner)}::{member.Name}";
        return IsForbiddenMember(owner, member, target) ? target : null;
    }

    private static bool IsForbiddenMember(Type owner, MemberInfo member, string target)
    {
        if (IsWholeType(owner))
        {
            return target != "System.Environment::get_NewLine";
        }

        if (ClockMembers.Contains(target))
        {
            return true;
        }

        return member is ConstructorInfo ctor
            && PathTakingStreams.Contains(TypeNames.Of(owner))
            && ctor.GetParameters() is [{ ParameterType: var first }, ..]
            && first == typeof(string);
    }

    private static bool IsWholeType(Type type)
    {
        var name = TypeNames.Of(type);
        var ns = type.Namespace ?? "";
        // I/O가 없는 값 열거형이라 Core의 인증서 판정(PORTAL-001)이 오류 종류를 받을 때만 허용한다.
        if (name == "System.Net.Security.SslPolicyErrors")
        {
            return false;
        }

        return WholeTypes.Contains(name)
            || WholeNamespaces.Any(n => ns == n || ns.StartsWith(n + ".", StringComparison.Ordinal));
    }

    private static Type Unwrap(Type type)
    {
        var current = type;
        while (current.HasElementType)
        {
            current = current.GetElementType()!;
        }

        return current;
    }
}
