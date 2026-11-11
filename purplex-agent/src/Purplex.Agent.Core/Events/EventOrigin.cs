namespace Purplex.Agent.Core.Events;

/// <summary>이벤트가 온 파이프. 메모리 큐는 LDAP·RPC가 함께 쓰므로 항목마다 출처를 담는다(RPC-001 BR-36).</summary>
public enum EventOrigin
{
    Ldap,
    Rpc,
}
