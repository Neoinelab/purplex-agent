using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Accounts;

/// <summary>
/// 규칙 문서의 계정 이름과 SDDL 별칭을 OS로 SID 글자로 바꾼다(BR-63). 풀지 못한 이름은 표에서 뺀다(BR-64).
/// 결과를 저장하지 않고 부를 때마다 OS에 묻는다.
/// </summary>
public sealed class WindowsSidResolver : ISidResolver
{
    public IReadOnlyDictionary<string, string> Resolve(IReadOnlyList<RuleLookup> lookups)
    {
        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var lookup in lookups)
        {
            var sid = Translate(lookup);
            if (sid is not null)
            {
                table[lookup.Value] = sid;
            }
        }

        return table;
    }

    private static string? Translate(RuleLookup lookup)
    {
        try
        {
            return lookup.Kind == RuleLookupKind.SddlAlias
                ? new RawSecurityDescriptor("O:" + lookup.Value).Owner?.Value
                : ((SecurityIdentifier)new NTAccount(lookup.Value).Translate(typeof(SecurityIdentifier))).Value;
        }
        catch (Exception exception) when (exception is IdentityNotMappedException or SystemException)
        {
            // 도메인에 닿지 못하는 경우도 "못 풀었음"으로 같게 다룬다. 정규화가 이름을 그대로 두고 경고한다.
            return null;
        }
    }
}
