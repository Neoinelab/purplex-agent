namespace Purplex.Agent.Core.Applying;

/// <summary>적용 실패 한 건의 사유 문구와 로그에 적을 종류. 거부와 시간 초과가 같은 처리 경로를 쓰게 묶는다.</summary>
internal sealed record ApplyFailure(string ReasonText, ApplyResult Result, string Kind);
