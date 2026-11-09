using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Logging;

/// <summary>Core가 운영 로그를 남기는 포트. 로그 파일 쓰기는 바깥 프로젝트가 맡는다.</summary>
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "LDAP-001 테스트 계약이 정한 멤버 이름이다. 이 프로젝트는 C#만 쓴다.")]
public interface IAgentLog
{
    void Information(string message);

    void Warning(string message);

    void Error(string message);
}
