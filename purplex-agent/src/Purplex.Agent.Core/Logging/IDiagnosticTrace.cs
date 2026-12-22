namespace Purplex.Agent.Core.Logging;

/// <summary>
/// 로그 수준이 Debug일 때만 파일에 남는 진단 줄의 포트. 사건 하나에 한 줄씩 남기고 빈도 제한을 걸지 않는다.
/// 운영 로그 포트와 따로 둔 이유는 그 포트의 구현이 여럿이라 수준을 더하면 모두 고쳐야 하기 때문이다.
/// </summary>
public interface IDiagnosticTrace
{
    void Write(string message);
}
