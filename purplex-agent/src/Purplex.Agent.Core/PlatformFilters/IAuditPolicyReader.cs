namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>감사 정책 "RPC Events"를 읽은 결과. 오류 코드가 0이면 성공이다.</summary>
public sealed record AuditPolicyReading(uint ErrorCode, bool SuccessEnabled, bool FailureEnabled)
{
    public bool Succeeded => ErrorCode == 0;
}

/// <summary>감사 정책 읽기 포트. 쓰기 멤버를 두지 않는다(BR-35).</summary>
public interface IAuditPolicyReader
{
    AuditPolicyReading ReadRpcEvents();
}
