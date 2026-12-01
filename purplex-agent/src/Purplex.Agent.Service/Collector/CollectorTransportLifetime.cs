using Microsoft.Extensions.Hosting;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Infrastructure.Collector;
using Purplex.Agent.Service.Runtime;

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

/// <summary>열린 Collector 스트림과 보낸 이벤트 기록을 닫는다(COLL-001 BR-72·BR-78 3단계).</summary>
public sealed class CollectorStreams
{
    private readonly IEventTransport _transport;
    private readonly SentEventLogFile _sentLog;

    public CollectorStreams(IEventTransport transport, SentEventLogFile sentLog)
    {
        _transport = transport;
        _sentLog = sentLog;
    }

    /// <summary>컨테이너의 전송 창구가 Collector 창구일 때만 닫을 스트림이 있다. 다른 창구를 끼운 호스트에서는 할 일이 없다.</summary>
    public async Task CloseAsync(CancellationToken cancellationToken)
    {
        if (_transport is CollectorEventTransport collector)
        {
            await collector.CloseAllAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public ValueTask FlushSentLogAsync() => _sentLog.DisposeAsync();
}

/// <summary>
/// Collector 전송과 WAL의 시작과 멈춤(COLL-001 BR-77, PIPE-001 BR-32·BR-44). 보호 경로보다 먼저 등록해 consumer가 멈춘 뒤에 멈춘다.
/// 멈출 때 메모리 큐 옮기기와 스트림 닫기를 함께 하고(각 5,000ms 상한), 보낸 이벤트 기록을 쓴 뒤 진행 위치를 저장한다.
/// </summary>
public sealed class CollectorTransportLifetime : IHostedService
{
    private readonly CollectorStreams _streams;
    private readonly CollectorVerifyNotice _notice;
    private readonly EventWalWork _wal;

    public CollectorTransportLifetime(CollectorStreams streams, CollectorVerifyNotice notice, EventWalWork wal)
    {
        _streams = streams;
        _notice = notice;
        _wal = wal;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _notice.Write();
        _wal.Start();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // 함께 하면 멈춤이 5,000ms 남짓에 끝난다. 차례로 하면 스트림 닫기 5,000ms가 더 붙는다(PIPE-001 BR-47).
        await Task.WhenAll(_wal.SpillAsync(cancellationToken), _streams.CloseAsync(cancellationToken)).ConfigureAwait(false);
        await _streams.FlushSentLogAsync().ConfigureAwait(false);
        await _wal.FinishAsync().ConfigureAwait(false);
    }
}
