using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>배포 문서를 검증·정규화한 결과. 오류가 없으면 통과이다. 함수 위치를 구하지 못한 경우는 따로 표시한다.</summary>
public sealed record RuleCheckResult(IReadOnlyList<string> Errors, bool OffsetsUnavailable)
{
    public Purplex.Agent.Core.Hook.HookDocument? PreparedLdap { get; init; }
    /// <summary>정규화한 문서의 갱신 시각. 저장한 파일의 수정 시각을 여기에 맞춘다.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }
}

/// <summary>
/// 배포 문서를 purplex-rules.dll로 검증·정규화하는 일(PORTAL-002 BR-5). 저장 전에 한다.
/// 종류마다 문서를 만드는 방법(LDAP은 후킹 설정 문서까지, RPC는 공유 메모리 칸 크기까지)이 달라 만드는 함수를 받는다.
/// </summary>
public sealed class RuleDocumentCheck
{
    private readonly Func<RuleFileContent, RuleCheckResult> _check;

    public RuleDocumentCheck(Func<RuleFileContent, RuleCheckResult> check)
    {
        _check = check;
    }

    public RuleCheckResult Check(RuleFileContent file) => _check(file);
}
