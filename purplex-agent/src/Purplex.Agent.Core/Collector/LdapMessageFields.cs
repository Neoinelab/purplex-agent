using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Collector;

/// <summary>LDAP 메시지의 DLL 값 12개(10~21)와 맞은 규칙 이름(31)을 채운다(COLL-001 4.4절). 자리가 없는 값은 보내지 않는다(BR-31).</summary>
internal static class LdapMessageFields
{
    private const int Operation = 10;
    private const int SourceIp = 11;
    private const int SourcePort = 12;
    private const int User = 13;
    private const int Dn = 14;
    private const int Filter = 15;
    private const int Scope = 16;
    private const int Oid = 17;
    private const int Attributes = 18;
    private const int Action = 19;
    private const int NewDn = 20;
    private const int RequestValueSize = 21;
    private const int MatchedRuleName = 31;

    public static void Add(CollectorMessageDraft draft, NormalizedEvent item, bool withRuleName)
    {
        var entry = item.Source;
        draft.Texts[Operation] = entry.Operation;
        draft.Texts[SourceIp] = CollectorAddressForm.Unify(entry.SourceIp);
        draft.Texts[SourcePort] = entry.SourcePort;
        draft.Texts[User] = entry.User;
        draft.Texts[Dn] = entry.Dn;
        draft.Texts[Filter] = entry.Filter;
        draft.Texts[Scope] = entry.Scope;
        draft.Texts[Oid] = entry.Oid;
        draft.Lists[Attributes] = entry.Attributes;
        draft.Texts[Action] = item.Verdict;
        draft.Texts[NewDn] = entry.NewDn;

        // proto 필드가 32비트라 넘는 값은 상한으로 보낸다(BR-27).
        draft.Numbers[RequestValueSize] = (int)Math.Clamp(entry.RequestValueSize, 0, int.MaxValue);
        if (withRuleName)
        {
            draft.Texts[MatchedRuleName] = entry.MatchedRuleName;
        }
    }
}
