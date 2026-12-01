using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.WindowsLog;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// Windows 이벤트 로그 출력의 시작과 멈춤(PIPE-001 BR-57~BR-60·BR-65). 시작 때 원본을 확인·등록하고 배경 쓰기를 돌린다.
/// 다른 호스트 서비스보다 먼저 등록해 가장 늦게 멈춘다. 그래야 멈추는 동안의 경고도 대기열에 들어간다.
/// </summary>
public sealed class WindowsEventLogLifetime : IHostedService, IDisposable
{
    private readonly WindowsEventLogOutput _output;
    private readonly CancellationTokenSource _stop = new();
    private Task? _writing;

    public WindowsEventLogLifetime(WindowsEventLogOutput output)
    {
        _output = output;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // 원본 등록은 레지스트리를 쓰므로 시작을 붙잡지 않게 배경에서 한다.
        var token = _stop.Token;
        _writing = Task.Run(
            async () =>
            {
                _output.Start();
                await _output.RunAsync(token).ConfigureAwait(false);
            },
            CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_writing is null)
        {
            return;
        }

        await _stop.CancelAsync().ConfigureAwait(false);
        try
        {
            await _writing.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 멈추라는 요청이다. 대기열에 남은 항목은 버린다(주 로그에는 이미 남아 있다).
        }
    }

    public void Dispose() => _stop.Dispose();
}
