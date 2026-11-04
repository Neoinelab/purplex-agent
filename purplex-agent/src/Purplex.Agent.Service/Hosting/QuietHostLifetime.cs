using Microsoft.Extensions.Hosting;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 콘솔 호스트의 수명. 종료 신호는 호출자의 취소 토큰이 맡으므로 프로세스 전역 신호 처리기와 상태 메시지를 등록하지 않는다.
/// 서비스로 뜰 때는 WindowsServiceLifetime이 이 등록을 덮는다.
/// </summary>
public sealed class QuietHostLifetime : IHostLifetime
{
    public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
