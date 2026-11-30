using Microsoft.Extensions.Hosting;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Infrastructure.Collector;

namespace Purplex.Agent.Service.Collector;

/// <summary>검증 생략 경고 L409. TLS를 쓸 때만 뜻이 있다(COLL-001 BR-60·BR-64).</summary>
public sealed class CollectorVerifyNotice
{
    private readonly AgentSettings _settings;
    private readonly IAgentLog _log;

    public CollectorVerifyNotice(AgentSettings settings, IAgentLog log)
    {
        _settings = settings;
        _log = log;
    }

    public void Write()
    {
        if (_settings.GrpcTls && _settings.GrpcInsecureSkipVerify)
        {
            _log.Warning(CollectorLogText.SkipVerify);
        }
    }
}

/// <summary>
/// Collector 전송의 시작과 멈춤(COLL-001 BR-77·BR-78). 보호 경로보다 먼저 등록해 consumer가 멈춘 뒤에 멈춘다.
/// 멈출 때 열린 스트림을 5,000ms 안에 닫고 보낸 이벤트 기록의 남은 줄을 쓴다.
/// </summary>
public sealed class CollectorTransportLifetime : IHostedService
{
    private readonly IEventTransport _transport;
    private readonly SentEventLogFile _sentLog;
    private readonly CollectorVerifyNotice _notice;

    public CollectorTransportLifetime(IEventTransport transport, SentEventLogFile sentLog, CollectorVerifyNotice notice)
    {
        _transport = transport;
        _sentLog = sentLog;
        _notice = notice;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _notice.Write();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // 컨테이너의 전송 창구가 Collector 창구일 때만 닫을 스트림이 있다. 다른 창구를 끼운 호스트에서는 할 일이 없다.
        if (_transport is CollectorEventTransport collector)
        {
            await collector.CloseAllAsync(cancellationToken).ConfigureAwait(false);
        }

        await _sentLog.DisposeAsync().ConfigureAwait(false);
    }
}
