using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Accounts;

/// <summary>
/// 규칙 문서의 계정 이름과 SDDL 별칭을 OS로 SID 글자로 바꾼다(BR-63). 실패는 원인으로 돌려준다(AGT-002 BR-1).
/// 결과를 저장하지 않고 부를 때마다 OS에 묻는다.
/// </summary>
public sealed class WindowsSidResolver : ISidResolver
{
    public SidLookupResult Resolve(RuleLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        try
        {
            var sid = Translate(lookup);
            return sid is null
                ? new SidLookupResult(SidLookupStatus.TransientFailure, null)
                : new SidLookupResult(SidLookupStatus.Resolved, sid);
        }
        catch (IdentityNotMappedException)
        {
            return new SidLookupResult(SidLookupStatus.NameNotFound, null);
        }
        catch (SystemException)
        {
            // 도메인에 닿지 못하는 경우처럼 이름이 틀렸다고 말할 수 없는 실패다. 기억한 SID를 지키고 곧 다시 묻게 한다.
            return new SidLookupResult(SidLookupStatus.TransientFailure, null);
        }
    }

    private static string? Translate(RuleLookup lookup) => lookup.Kind == RuleLookupKind.SddlAlias
        ? new RawSecurityDescriptor("O:" + lookup.Value).Owner?.Value
        : ((SecurityIdentifier)new NTAccount(lookup.Value).Translate(typeof(SecurityIdentifier))).Value;
}
