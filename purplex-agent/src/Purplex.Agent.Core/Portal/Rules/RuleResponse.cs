namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// 배포·조회 응답. Payload는 4.3·3.9·3.10절의 JSON이다(키 순서 고정, PORTAL-001 BR-27 표기).
/// 조회 응답이면 <see cref="Pull"/>이 있어 header 뒤에 문서·버전·시각·ruleUpdated·notInjectedReason이 붙는다.
/// </summary>
public sealed record RuleResponse(bool Success, string Message, IReadOnlyList<string> ValidationErrors)
{
    public RulePullFields? Pull { get; init; }

    public string Payload => RulePayloadWriter.Write(this);
}

/// <summary>조회 응답(BR-31)에 header 뒤로 붙는 필드. Version은 없으면 null이고 JSON null로 적는다.</summary>
public sealed record RulePullFields(string Document, string? Version, string UpdatedAt, bool RuleUpdated)
{
    /// <summary>ruleUpdated가 false인 이유("waiting: …" 또는 "error: …"). true면 빈 글자이다.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>정렬과 개수 제한을 마친 목록(PORTAL-004 BR-22).</summary>
    public IReadOnlyList<NotInjectedItem> NotInjected { get; init; } = [];
}
