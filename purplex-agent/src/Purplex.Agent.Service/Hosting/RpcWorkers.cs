using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>RPC 주기 처리 시작과 공용 consumer 시작(시작 경로 7번). consumer는 두 보호가 함께 쓰므로 멈춤은 서비스 전체가 맡는다.</summary>
public sealed class RpcWork
{
    private readonly IBackgroundWork _periodic;
    private readonly ISharedConsumer _consumer;
    private readonly RpcInjectionHost? _injection;

    public RpcWork(IBackgroundWork periodic, ISharedConsumer consumer, RpcInjectionHost? injection = null)
    {
        _periodic = periodic;
        _consumer = consumer;
        _injection = injection;
    }

    public void Start()
    {
        _periodic.Start();
        _consumer.StartOnce();
        _injection?.Start();
    }

    public Task StopAsync() => _periodic.StopAsync();

    public Task StopInjectionAsync() => _injection?.StopAsync() ?? Task.CompletedTask;
}

/// <summary>RPC 시작 경로의 6~7단계(파이프 서버, 주기 처리와 consumer)와 멈출 때의 순서: 파이프, 주기 처리(RPC-004 BR-22).</summary>
public sealed class RpcWorkers
{
    private readonly IRpcPipeStarter _pipe;
    private readonly RpcWork _work;

    public RpcWorkers(IRpcPipeStarter pipe, RpcWork work)
    {
        _pipe = pipe;
        _work = work;
    }

    public async Task OpenAsync(CancellationToken cancellationToken)
    {
        await _pipe.OpenServersAsync(cancellationToken).ConfigureAwait(false);
        // 파이프를 여는 동안 멈춤 요청이 왔다면 멈춘 서비스에서 주기 처리를 시작하지 않는다(BR-23).
        cancellationToken.ThrowIfCancellationRequested();
        _work.Start();
    }

    public async Task StopAsync()
    {
        await _work.StopInjectionAsync().ConfigureAwait(false);
        await _pipe.CloseServersAsync().ConfigureAwait(false);
        await _work.StopAsync().ConfigureAwait(false);
    }
}

/// <summary>
/// RPC 시작 경로 전체(RPC-004 BR-10). 단계가 던진 예외는 이 바깥 경계에서 잡아 로그와 사유로 남기고, 그 뒤 단계는 하지 않는다(BR-18).
/// 서비스가 멈추라는 요청으로 취소된 것은 오류가 아니다.
/// </summary>
public sealed class RpcStartSequence
{
    private readonly RpcRuleStep _rules;
    private readonly RpcWorkers _workers;
    private readonly StartPathFailureReporter _failures;

    public RpcStartSequence(RpcRuleStep rules, RpcWorkers workers, StartPathFailureReporter failures)
    {
        _rules = rules;
        _workers = workers;
        _failures = failures;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _rules.Run(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await _workers.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && cancellationToken.IsCancellationRequested)
        {
            // 서비스가 멈추는 중이다. 컨테이너가 이미 버려져 나는 ObjectDisposedException도 오류가 아니므로 사유를 켜지 않는다.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _failures.Report(exception);
        }
    }
}

/// <summary>
/// RPC 시작 경로를 배경 작업으로 띄우고(BR-11), 멈출 때 취소해 기다린 뒤 파이프와 주기 처리를 멈춘다(BR-22).
/// 멈추면 다시 시작하지 않는다(BR-24).
/// </summary>
public sealed class RpcProtectionHost
{
    private const string SlowStopWarning = "RPC 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다";

    private readonly BackgroundStartPath _launcher;
    private readonly RpcStartSequence _flow;
    private readonly RpcWorkers _closer;

    public RpcProtectionHost(BackgroundStartPath launcher, RpcStartSequence flow, RpcWorkers closer)
    {
        _launcher = launcher;
        _flow = flow;
        _closer = closer;
    }

    public void Start() => _launcher.Launch(_flow.RunAsync);

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _launcher.CancelAndWaitAsync(SlowStopWarning, cancellationToken).ConfigureAwait(false);
        await _closer.StopAsync().ConfigureAwait(false);
    }
}
