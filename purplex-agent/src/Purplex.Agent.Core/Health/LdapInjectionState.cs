using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Health;

/// <summary>LDAP DLL이 보호 시작을 알린 뒤 해제나 끊김이 없었는지(BR-20 dllInjected).</summary>
public sealed class LdapInjectionState : IProtectionEventSink
{
    private volatile bool _injected;

    public bool Injected => _injected;

    public void OnProtectionAdded() => _injected = true;

    public void OnProtectionRemoved(string reason) => _injected = false;
}
