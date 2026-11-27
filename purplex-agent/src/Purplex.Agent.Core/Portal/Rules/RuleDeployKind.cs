namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>배포·조회·선적재가 다루는 규칙 종류.</summary>
public enum RuleDeployKind
{
    Ldap,
    Rpc,
}

/// <summary>시작 경로가 배포를 받을 수 없게 된 원인(M6, BR-20).</summary>
public enum RuleStartFailure
{
    NotSystem,
    OffsetsUnavailable,
    PathError,
}

/// <summary>응답·로그 문구에 쓰는 종류 글자(<c>LDAP</c>·<c>RPC</c>)와 문서 kind 이름.</summary>
internal static class RuleKindText
{
    public static string Label(RuleDeployKind kind) => kind == RuleDeployKind.Ldap ? "LDAP" : "RPC";

    public static string DocumentKind(RuleDeployKind kind) => kind == RuleDeployKind.Ldap ? "LdapRuleSet" : "RpcRuleSet";
}
