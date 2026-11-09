namespace Purplex.Agent.Core.Offsets;

/// <summary>
/// 찾을 함수 14개와 후보 이름(스펙 4.4절). 이름은 Windows의 ntdsai.dll이 정한 외부 이름이라 새로 지을 수 없다.
/// Windows 빌드마다 이름이 달라 후보가 여럿인 키가 있다.
/// </summary>
internal static class FunctionTargetTable
{
    private const string Conn = "@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@";
    private const string Request = "PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@";

    public static IReadOnlyList<FunctionTarget> All { get; } =
    [
        Single("addRequest", $"?AddRequest{Conn}{Request}5H@Z"),
        Single("delRequest", $"?DelRequest{Conn}{Request}5H@Z"),
        Single("modifyRequest", $"?ModifyRequest{Conn}{Request}5H@Z"),
        Single("modifyDNRequest", $"?ModifyDNRequest{Conn}{Request}5H@Z"),
        Single("compareRequest", $"?CompareRequest{Conn}{Request}5@Z"),
        new FunctionTarget(
            "searchRequest",
            [
                new SymbolCandidate($"?SearchRequest{Conn}HPEAHPEAVLDAP_REQUEST@@KPEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@6PEAKPEAPEAUberval@@@Z", 1),
                new SymbolCandidate($"?SearchRequest{Conn}HPEAHPEAVLDAP_REQUEST@@KPEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@6PEAU_SEARCH_LOGGING@@PEAKPEAPEAUberval@@@Z", 2),
            ],
            "searchRequestVersion"),
        new FunctionTarget(
            "extendedRequest",
            [
                new SymbolCandidate($"?ExtendedRequest{Conn}PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@5PEAULDAPOID@@5@Z", 5),
                new SymbolCandidate($"?ExtendedRequest{Conn}PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAULDAPString@@4PEAULDAPOID@@4@Z", 4),
            ],
            "extendedRequestVersion"),
        Single("init", "?Init@LDAP_CONN@@QEAAHPEAUsockaddr@@KPEAU_ATQ_CONTEXT_PUBLIC@@K@Z"),
        Single("cleanup", "?Cleanup@LDAP_CONN@@QEAAXXZ"),
        Single("setSecurityContextAtts", "?SetSecurityContextAtts@LDAP_CONN@@AEAA?AW4_enum1@@PEAVLDAP_SECURITY_CONTEXT@@KKHPEAULDAPString@@@Z"),
        Single("getUserNameA", "?GetUserNameA@LDAP_SECURITY_CONTEXT@@QEAAXPEAPEAG@Z"),
        new FunctionTarget(
            "getUserSIDFromCurrentToken",
            [
                new SymbolCandidate("?GetUserSIDFromCurrentToken@@YAKPEAU_THSTATE@@PEAPEAX@Z"),
                new SymbolCandidate("GetUserSIDFromCurrentToken"),
            ]),
        Single("impersonateAnyClient", "ImpersonateAnyClient"),
        Single("unImpersonateAnyClient", "UnImpersonateAnyClient"),
    ];

    private static FunctionTarget Single(string key, string name) => new(key, [new SymbolCandidate(name)]);
}
