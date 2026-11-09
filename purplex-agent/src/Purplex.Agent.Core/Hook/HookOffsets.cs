namespace Purplex.Agent.Core.Hook;

/// <summary>후킹할 함수 위치 16개. 순서는 후킹 설정 문서의 offsets 키 순서(BR-19)와 같다.</summary>
public sealed class HookOffsets
{
    public HookOffsets(IReadOnlyList<uint> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != KeyNames.Count)
        {
            throw new ArgumentException($"함수 위치는 {KeyNames.Count}개여야 합니다 ({values.Count}개)", nameof(values));
        }

        Values = values;
    }

    public static IReadOnlyList<string> KeyNames { get; } =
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

    public IReadOnlyList<uint> Values { get; }
}
