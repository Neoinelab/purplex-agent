using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Health;

/// <summary>켜진 채널의 규칙 수·버전과 마지막 공유 메모리 쓰기 시각(BR-19). 꺼진 채널은 0과 빈 글자다.</summary>
internal sealed class HealthRuleFigures
{
    private readonly PublishedRuleSet? _ldap;
    private readonly PublishedRuleSet? _rpc;

    public HealthRuleFigures(PublishedRuleLedger ledger, ProtectionMode mode)
    {
        _ldap = mode == ProtectionMode.Rpc ? null : ledger.Read(EventOrigin.Ldap);
        _rpc = mode == ProtectionMode.Ldap ? null : ledger.Read(EventOrigin.Rpc);
    }

    public int LdapCount => _ldap?.RuleCount ?? 0;

    public string LdapVersion => _ldap?.Version ?? string.Empty;

    public int RpcCount => _rpc?.RuleCount ?? 0;

    public string RpcVersion => _rpc?.Version ?? string.Empty;

    public DateTimeOffset? LastWrittenAt => (_ldap, _rpc) switch
    {
        ({ } ldap, { } rpc) => ldap.WrittenAt >= rpc.WrittenAt ? ldap.WrittenAt : rpc.WrittenAt,
        ({ } ldap, null) => ldap.WrittenAt,
        (null, { } rpc) => rpc.WrittenAt,
        _ => null,
    };
}
