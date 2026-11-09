namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 스펙 4.4절의 찾는 함수 표를 시험 쪽에 따로 적은 것이다. 제품 코드의 표를 베끼지 않아야 표가 틀렸을 때 시험이 잡는다.
/// 위치는 키 순서대로 0x1010, 0x1020, ...을 쓴다(기본 시험 PE의 실행 가능 섹션 0x1000~0x5000 안).
/// </summary>
internal static class OffsetCandidates
{
    public const string SearchWithoutLogging =
        "?SearchRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@HPEAHPEAVLDAP_REQUEST@@KPEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@6PEAKPEAPEAUberval@@@Z";

    public const string SearchWithLogging =
        "?SearchRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@HPEAHPEAVLDAP_REQUEST@@KPEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@6PEAU_SEARCH_LOGGING@@PEAKPEAPEAUberval@@@Z";

    public const string ExtendedWithControls =
        "?ExtendedRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@5PEAULDAPOID@@5@Z";

    public const string ExtendedWithoutControls =
        "?ExtendedRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAULDAPString@@4PEAULDAPOID@@4@Z";

    public const string SidDecorated = "?GetUserSIDFromCurrentToken@@YAKPEAU_THSTATE@@PEAPEAX@Z";

    public const string SidPlain = "GetUserSIDFromCurrentToken";

    /// <summary>함수 키 14개의 후보(스펙 4.4절, 위에서부터 순서대로).</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ByKey { get; } = new Dictionary<string, IReadOnlyList<string>>
    {
        ["addRequest"] = ["?AddRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@5H@Z"],
        ["delRequest"] = ["?DelRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@5H@Z"],
        ["modifyRequest"] = ["?ModifyRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@5H@Z"],
        ["modifyDNRequest"] = ["?ModifyDNRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@5H@Z"],
        ["compareRequest"] = ["?CompareRequest@LDAP_CONN@@AEAA?AW4_enum1@@PEAU_THSTATE@@PEAVLDAP_REQUEST@@PEAULDAPMsg@@PEAPEAUReferral_@@PEAPEAUControls_@@PEAULDAPString@@5@Z"],
        ["searchRequest"] = [SearchWithoutLogging, SearchWithLogging],
        ["extendedRequest"] = [ExtendedWithControls, ExtendedWithoutControls],
        ["init"] = ["?Init@LDAP_CONN@@QEAAHPEAUsockaddr@@KPEAU_ATQ_CONTEXT_PUBLIC@@K@Z"],
        ["cleanup"] = ["?Cleanup@LDAP_CONN@@QEAAXXZ"],
        ["setSecurityContextAtts"] = ["?SetSecurityContextAtts@LDAP_CONN@@AEAA?AW4_enum1@@PEAVLDAP_SECURITY_CONTEXT@@KKHPEAULDAPString@@@Z"],
        ["getUserNameA"] = ["?GetUserNameA@LDAP_SECURITY_CONTEXT@@QEAAXPEAPEAG@Z"],
        ["getUserSIDFromCurrentToken"] = [SidDecorated, SidPlain],
        ["impersonateAnyClient"] = ["ImpersonateAnyClient"],
        ["unImpersonateAnyClient"] = ["UnImpersonateAnyClient"],
    };

    /// <summary>후킹 설정 문서 offsets의 키 16개(부록 A.10 순서, 스펙에서 옮겨 적음).</summary>
    public static IReadOnlyList<string> AllKeys { get; } =
    [
        "addRequest",
        "delRequest",
        "modifyRequest",
        "modifyDNRequest",
        "compareRequest",
        "searchRequest",
        "searchRequestVersion",
        "extendedRequest",
        "extendedRequestVersion",
        "init",
        "cleanup",
        "setSecurityContextAtts",
        "getUserNameA",
        "getUserSIDFromCurrentToken",
        "impersonateAnyClient",
        "unImpersonateAnyClient",
    ];

    /// <summary>함수 키 14개(버전 표시 키 제외)를 부록 A.10 순서로.</summary>
    public static IReadOnlyList<string> FunctionKeys { get; } = AllKeys.Where(key => !key.EndsWith("Version", StringComparison.Ordinal)).ToList();

    /// <summary>키마다 정한 위치. 키 순서대로 0x1010, 0x1020, ...</summary>
    public static uint PositionOf(string key) => 0x1000u + (uint)(FunctionKeys.ToList().IndexOf(key) + 1) * 0x10u;

    /// <summary>
    /// 모든 키를 export에 두는 이름 표. 후보가 여럿인 키는 <paramref name="chosen"/>에 적은 후보 하나만 두고,
    /// 적지 않으면 첫 후보를 둔다. <paramref name="missing"/>의 키는 뺀다.
    /// </summary>
    public static Dictionary<string, uint> ExportsExcept(IEnumerable<string> missing, params string[] chosen)
    {
        var skipped = missing.ToHashSet(StringComparer.Ordinal);
        var exports = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (var key in FunctionKeys.Where(key => !skipped.Contains(key)))
        {
            var candidates = ByKey[key];
            var name = candidates.FirstOrDefault(candidate => chosen.Contains(candidate, StringComparer.Ordinal)) ?? candidates[0];
            exports[name] = PositionOf(key);
        }

        return exports;
    }
}
