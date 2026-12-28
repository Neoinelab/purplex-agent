namespace Purplex.Agent.Core.Startup;

/// <summary>주입 시도 앞에 빌드 확인을 둔다. 확인을 통과하지 못하면 안쪽 시도를 부르지 않는다(LDAP-002 BR-101). LDAP 주입에만 쓴다.</summary>
public sealed class BuildCheckedAttempt : IInjectionAttempt
{
    private readonly IInjectionAttempt _inner;
    private readonly ILoadedBuildCheck _check;

    public BuildCheckedAttempt(IInjectionAttempt inner, ILoadedBuildCheck check)
    {
        _inner = inner;
        _check = check;
    }

    public AttemptResult Run(InjectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _check.FindProblem(request.ProcessId) ?? _inner.Run(request);
    }

    public ProtectionRead ReadProtection(InjectionRequest request) => _inner.ReadProtection(request);
}
