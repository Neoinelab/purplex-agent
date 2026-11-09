using System.Security.Principal;

namespace Purplex.Agent.Infrastructure.Markers;

/// <summary>
/// 표시 파일에 전체 권한을 줄 계정 목록(BR-41). 운영 기본값은 SYSTEM과 Administrators뿐이다.
/// 계정을 더하는 <see cref="With"/>는 권한 없는 계정으로 도는 시험이 쓰며, 운영 조립은 <see cref="Production"/>만 쓴다.
/// 소유자 확인(BR-45)은 여기 목록과 상관없이 늘 SYSTEM·Administrators만 허용한다.
/// </summary>
public sealed record MarkerAccess(IReadOnlyList<SecurityIdentifier> Accounts)
{
    public static MarkerAccess Production { get; } = new(
    [
        new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
        new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
    ]);

    public MarkerAccess With(SecurityIdentifier account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return Accounts.Contains(account) ? this : new MarkerAccess([.. Accounts, account]);
    }
}
