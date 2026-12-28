namespace Purplex.Agent.Core.Startup;

/// <summary>제거 신호(<c>Global\PurplexLdapUnload</c>)를 만들거나 열어 꺼진 상태로 맞추는 포트(BR-28). 서비스는 신호를 켜지 않고 제거 정리 명령만 켠다(INS-003 BR-26).</summary>
public interface IUnloadSignal
{
    /// <summary>알려진 실패는 이유 글자로 돌려주고(null이 성공), 예상 못 한 예외는 던져 시작 경로의 바깥 경계까지 올라가게 한다.</summary>
    string? PrepareCleared();

    /// <summary>신호가 지금 켜져 있는지. 상태를 읽지 못하면 켜진 것으로 본다. DLL을 빼려는 중에 다시 주입하지 않게 한다.</summary>
    bool IsSignaled();
}

/// <summary>파이프 서버를 시작하는 포트(BR-27의 3단계).</summary>
public interface IPipeStarter
{
    /// <summary>파이프의 첫 만들기 결과를 돌려준다. true면 성공이다(BR-30).</summary>
    Task<bool> StartAsync(CancellationToken cancellationToken);

    Task StopAsync();
}

/// <summary>주기 처리와 consumer를 함께 시작하고 멈추는 포트(BR-62).</summary>
public interface IBackgroundWork
{
    void Start();

    Task StopAsync();
}

/// <summary>규칙 파일 감시를 시작하는 포트(BR-26).</summary>
public interface IRuleWatcher
{
    /// <summary>시작하지 못하면 IOException.</summary>
    void Start();
}

/// <summary>파일이 있는지 묻는 포트(BR-32).</summary>
public interface IFileProbe
{
    bool Exists(string path);
}
