using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>감사 정책 읽기 호출 선언. 읽기만 있고 쓰기 API는 선언하지 않는다(BR-35).</summary>
internal static partial class AuditNativeMethods
{
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool AuditQuerySystemPolicy(in Guid subCategory, uint count, out nint policies);

    [LibraryImport("advapi32.dll")]
    internal static partial void AuditFree(nint buffer);
}
