using System.Runtime.InteropServices;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>감사 정책 하위 범주 "RPC Events"의 성공·실패 감사 여부를 읽는다. 정책을 바꾸지 않는다(BR-35).</summary>
public sealed class WindowsAuditPolicyReader : IAuditPolicyReader
{
    private const uint SuccessFlag = 1;
    private const uint FailureFlag = 2;

    private static readonly Guid RpcEvents = new("0cce922e-69ae-11d9-bed3-505054503030");

    public AuditPolicyReading ReadRpcEvents()
    {
        if (!AuditNativeMethods.AuditQuerySystemPolicy(RpcEvents, 1, out var buffer))
        {
            return new AuditPolicyReading((uint)Marshal.GetLastPInvokeError(), false, false);
        }

        try
        {
            // AUDIT_POLICY_INFORMATION: 하위 범주 GUID(16바이트) 다음 32비트 감사 설정.
            var setting = (uint)Marshal.ReadInt32(buffer, 16);
            return new AuditPolicyReading(0, (setting & SuccessFlag) != 0, (setting & FailureFlag) != 0);
        }
        finally
        {
            AuditNativeMethods.AuditFree(buffer);
        }
    }
}
