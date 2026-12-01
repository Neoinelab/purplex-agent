namespace Purplex.Agent.Core.Events;

/// <summary>LDAP 일반 이벤트를 Windows 이벤트 로그 쪽으로 넘기는 자리(PIPE-001 BR-61·BR-64). 넣기만 하고 기다리지 않는다.</summary>
public interface IEventLogSink
{
    void OnLdapEvent(NormalizedEvent item);
}
