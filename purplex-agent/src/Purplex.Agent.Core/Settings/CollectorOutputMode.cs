namespace Purplex.Agent.Core.Settings;

/// <summary>GrpcOutputMode 값(COLL-001 BR-18). LDAP 메시지에 메타 정보와 맞은 규칙 이름을 채울지 정한다.</summary>
public enum CollectorOutputMode
{
    Raw,
    Enriched,
}
