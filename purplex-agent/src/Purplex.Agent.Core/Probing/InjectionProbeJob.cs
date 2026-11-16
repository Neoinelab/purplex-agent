using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Probing;

/// <summary>
/// 주기마다 RPC 프로세스를 훑는 배경 작업(RPC-002 3.3절). 시작하고 한 주기 뒤에 첫 조사를 하고(BR-9),
/// 이후 앞 조사가 끝난 때부터 한 주기를 기다리므로 조사가 겹치지 않는다(BR-10).
/// </summary>
public sealed class InjectionProbeJob : IBackgroundWork, IDisposable
{
    private readonly InjectionProbeOptions _options;
    private readonly object _gate = new();
    private CancellationTokenSource? _stop;
    private Task? _loop;
    private Task? _stopping;
    private bool _closed;

    public InjectionProbeJob(InjectionProbeOptions options) => _options = options;

    public event EventHandler<ScanResult>? ScanCompleted;

    /// <summary>Ldap 모드이거나 주기가 1 미만이면 아무것도 하지 않는다(BR-8). 두 번 시작해도 하나만 돈다.</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_closed || _loop is not null || _options.Mode == ProtectionMode.Ldap || _options.IntervalSec < 1)
            {
                return;
            }

            _stop = new CancellationTokenSource();
            var token = _stop.Token;
            _loop = Task.Run(() => RunAsync(token), CancellationToken.None);
        }
    }

    /// <summary>진행 중인 조사를 취소하고 끝난 것을 기다린다. 취소된 조사는 아무것도 바꾸지 않는다(BR-12).</summary>
    public Task StopAsync()
    {
        lock (_gate)
        {
            _closed = true;
            return _stopping ??= _stop is not null && _loop is not null
                ? StopCoreAsync(_stop, _loop)
                : Task.CompletedTask;
        }
    }

    private static async Task StopCoreAsync(CancellationTokenSource stop, Task loop)
    {
        await stop.CancelAsync().ConfigureAwait(false);
        try
        {
            await loop.ConfigureAwait(false);
        }
        finally
        {
            stop.Dispose();
        }
    }

    public void Dispose() => _ = StopAsync();

    // 조사 예외는 InjectionScanner가 실패 결과로 바꾸므로 여기서는 취소만 정상 종료로 본다.
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var interval = TimeSpan.FromSeconds(_options.IntervalSec);
        try
        {
            while (true)
            {
                await Task.Delay(interval, _options.Clock, cancellationToken).ConfigureAwait(false);
                var result = _options.Scanner.Scan(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                _options.Recorder.Record(result);
                ScanCompleted?.Invoke(this, result);
            }
        }
        catch (OperationCanceledException)
        {
            // 멈추라는 요청이다. 정상 종료다.
        }
    }
}
