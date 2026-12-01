using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Service.Health;

/// <summary>
/// 서비스가 멈출 때 상태 파일에 <c>off</c>를 한 번 쓴다(HEALTH-001 BR-31). 먼저 등록해 다른 멈춤 단계가 모두 끝난 뒤에 멈추고,
/// 판정 작업은 그보다 먼저 멈춘 상태다. 쓰기는 한 번만 시도하고 실패해도 멈춤을 계속한다.
/// </summary>
public sealed class HealthShutdownRecord : IHostedService
{
    private readonly IAgentHealthComposer _composer;
    private readonly IAgentStatusFile _file;
    private readonly HealthRoundReporting _reporting;

    public HealthShutdownRecord(IAgentHealthComposer composer, IAgentStatusFile file, HealthRoundReporting reporting)
    {
        _composer = composer;
        _file = file;
        _reporting = reporting;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken)
    {
        AgentHealth health;
        try
        {
            var off = HealthStatusLine.Off;
            health = _composer.Compose(_reporting.Clock.GetUtcNow(), _reporting.Reasons.Current) with { Status = off.Status, Message = off.Message };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _reporting.Log.Error(HealthLogTexts.RoundFailed(exception));
            return Task.CompletedTask;
        }

        Write(health);
        return Task.CompletedTask;
    }

    private void Write(AgentHealth health)
    {
        try
        {
            using var content = new MemoryStream(AgentHealthDocument.Write(health));
            _file.Replace(content);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _reporting.Log.Warning(HealthLogTexts.FileWriteFailed(_file.Path, exception));
        }
    }
}
