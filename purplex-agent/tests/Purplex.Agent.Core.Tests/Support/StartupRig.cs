using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 준비 -> 경로 고르기 -> 새 주입 또는 재연결까지의 주입 구간을 Fake 포트로 조립한다. 생성자 계약(Core.Startup):
/// <c>InjectionPreparer(IUnloadSignal unload, IHookDocumentSink sink, IPipeStarter pipe)</c>,
/// <c>InjectionRoutes(IInjectionPort port, IFileProbe files, InjectionPlan plan)</c>,
/// <c>InjectionPlan(string TargetImagePath, string DllPath)</c>,
/// <c>InjectionRunners(NewInjectionPath NewPath, ReconnectPath Reconnect, PathServices Services)</c>,
/// <c>InjectionStartup(InjectionPreparer preparer, InjectionRoutes routes, InjectionRunners runners)</c>.
/// <c>InjectionStartup.RunAsync(HookDocument? firstDocument, CancellationToken)</c>가 준비와 경로 고르기와 경로 실행을 순서대로 한다.
/// </summary>
internal sealed class StartupRig
{
    public StartupRig(FakeInjectionAttempt? attempt = null, FakeCrashMarkerFile? marker = null)
    {
        Path = new PathRig(marker ?? FakeCrashMarkerFile.WithValue(null), attempt ?? new FakeInjectionAttempt());
        Unload = new FakeUnloadSignal(Order);
        Sink = new FakeDocumentSink(Order);
        Pipe = new FakePipeStarter(Order);
        Port = new FakeInjectionPort(Order);
        Preparer = new InjectionPreparer(Unload, Sink, Pipe);
        Routes = new InjectionRoutes(Port, Files, Plan);
        Startup = new InjectionStartup(Preparer, Routes, new InjectionRunners(Path.NewPath, Path.Reconnect, Path.Services));
    }

    public CallOrder Order { get; } = new();

    public PathRig Path { get; }

    public FakeUnloadSignal Unload { get; }

    public FakeDocumentSink Sink { get; }

    public FakePipeStarter Pipe { get; }

    public FakeInjectionPort Port { get; }

    public FakeFileProbe Files { get; } = new();

    public InjectionPlan Plan { get; } = new(@"C:\TestSystem\lsass.exe", @"C:\TestApp\purplex-ldap.dll");

    public InjectionPreparer Preparer { get; }

    public InjectionRoutes Routes { get; }

    public InjectionStartup Startup { get; }

    public int AttemptCalls => Path.Attempt.Calls;

    public Task RunAsync(HookDocument? firstDocument) => Startup.RunAsync(firstDocument, CancellationToken.None);

    /// <summary>작업이 끝날 때까지 가짜 시계를 옮긴다.</summary>
    public void Finish(Task task) => Path.Drive(task.ContinueWith(_ => true, TaskScheduler.Default));
}
