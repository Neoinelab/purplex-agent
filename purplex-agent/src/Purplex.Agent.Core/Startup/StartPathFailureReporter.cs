namespace Purplex.Agent.Core.Startup;

/// <summary>시작 경로의 바깥 경계에서 잡은 예외를 로그와 주입 사유로 남긴다(BR-58). 서비스는 계속 돈다.</summary>
public sealed class StartPathFailureReporter
{
    private readonly PathServices _services;

    public StartPathFailureReporter(PathServices services)
    {
        _services = services;
    }

    public void Report(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var kind = exception.GetType().Name;
        _services.Log.Error($"LDAP 보호 시작 중 오류가 났습니다: {kind}");
        _services.SetInjectionReason(InjectionReasons.StartPathError(kind));
    }
}
