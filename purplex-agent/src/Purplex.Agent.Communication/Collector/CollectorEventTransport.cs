using Google.Protobuf;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// 전송 창구의 포트. Reasons가 있으면 LdapCollector·RpcCollector 자리를 켜고 끈다. SentLog가 있으면 "보냄"마다 기록한다.
/// AgentIp가 있으면 메시지를 만들 때마다 그 원천에서 agent_ip를 읽고(BR-29), 없으면 설정의 고정 값을 쓴다.
/// </summary>
public sealed record CollectorTransportPorts(ICollectorLinkFactory Links, TimeProvider Clock, IAgentLog Log)
{
    public Func<string>? AgentIp { get; init; }

    public StatusReasons? Reasons { get; init; }

    public ISentEventLog? SentLog { get; init; }
}

/// <summary>
/// Collector 전송 창구(COLL-001 BR-43~BR-53, BR-58~BR-65). 순서·쉬는 시간·실패 수는 Core <see cref="CollectorChannelBook"/>이 정하고,
/// 여기서는 연결·스트림·시간 제한만 다룬다. Collector 쪽 오류로는 예외를 던지지 않고 결과 세 가지 중 하나를 돌려준다.
/// </summary>
public sealed class CollectorEventTransport : IEventTransport, ICollectorTargetSink, IAsyncDisposable, IDisposable
{
    private const int MessageIdField = 1;
    private static readonly TimeSpan WriteLimit = TimeSpan.FromMilliseconds(5000);

    private readonly object _gate = new();
    private readonly object _reasonGate = new();
    private readonly CollectorTransportPorts _ports;
    private readonly CollectorMessageMaker _builder;
    private readonly CollectorStreamLimits _limits;
    private readonly CollectorLinkPool _links;
    private readonly CollectorStreamSet _streams;
    private readonly Dictionary<CollectorChannel, CollectorChannelBook> _books = [];
    private readonly Dictionary<CollectorChannel, IReadOnlyList<string>> _targets = [];

    public CollectorEventTransport(CollectorTransportSettings settings, CollectorTransportPorts ports)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(ports);
        _ports = ports;
        var fixedIp = settings.AgentIp;
        _builder = new CollectorMessageMaker(ports.AgentIp ?? (() => fixedIp));
        _limits = CollectorStreamLimits.From(settings);
        _links = new CollectorLinkPool(ports.Links, new CollectorCredentialFiles(settings.Tls, ports.Log), ports.Clock);
        _streams = new CollectorStreamSet(ports.Clock, ports.Log);
        foreach (var channel in Enum.GetValues<CollectorChannel>())
        {
            _books[channel] = new CollectorChannelBook(new CollectorChannelSetup(channel, settings.PauseInitialSec, settings.PauseMaxSec), ports.Clock, ports.Log);
            _targets[channel] = [];
        }
    }

    /// <summary>남는 노드의 스트림은 그대로 쓰고, 빠진 노드의 스트림은 배경에서 닫는다(BR-40).</summary>
    public void UseTargets(CollectorChannel channel, IReadOnlyList<string> addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        lock (_gate)
        {
            _targets[channel] = [.. addresses];
            _books[channel].UseTargets(addresses);
        }

        CloseLeftNodes(channel);
    }

    public Task<SendResult> SendAsync(NormalizedEvent item, CancellationToken cancellationToken) => SendAsync(item, stored: false, cancellationToken);

    /// <summary>WAL 이벤트는 따로 연 스트림으로 보내 새 이벤트와 동시에 나간다(BR-43·BR-50).</summary>
    public Task<SendResult> SendStoredAsync(NormalizedEvent item, CancellationToken cancellationToken) => SendAsync(item, stored: true, cancellationToken);

    private async Task<SendResult> SendAsync(NormalizedEvent item, bool stored, CancellationToken cancellationToken)
    {
        // 보내지 않는 이벤트도 "보냄"으로 끝내야 WAL에 쌓이지 않고, 예전 버전이 남긴 WAL 항목도 비워진다(BR-85).
        if (!CollectorEventTypes.IsSent(item.Source.Operation))
        {
            return SendResult.Sent;
        }

        var message = _builder.Build(item);
        var wire = CollectorMessageWire.ToWire(message);
        var size = wire.CalculateSize();
        if (CollectorMessageLimit.Violation(size) is { } tooLarge)
        {
            // 보내면 Collector가 받기 상한으로 스트림을 끊어 모든 노드가 실패한다. 이벤트 내용은 로그에 넣지 않는다(BR-32).
            _ports.Log.Warning(CollectorLogText.TooLarge(message.Channel, message.EventType, size));
            return SendResult.Unsendable(tooLarge);
        }

        var result = await SendToNodesAsync(message, new CollectorPayload(wire, stored), cancellationToken).ConfigureAwait(false);
        UpdateReason(message.Channel, _books[message.Channel]);
        return result;
    }

    public int ConsecutiveFailures(CollectorChannel channel) => _books[channel].ConsecutiveFailures;

    /// <summary>멈출 때 열린 스트림을 닫는다. 진행 중이던 닫기와 합쳐 5,000ms까지 기다린다(BR-78).</summary>
    public Task CloseAllAsync(CancellationToken cancellationToken) => _streams.CloseAllAsync(cancellationToken);

    /// <summary>응답을 기다리지 않고 스트림과 연결을 모두 놓는다. 차분한 닫기는 <see cref="CloseAllAsync"/>가 한다.</summary>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        _streams.GiveUpAll();
        _links.Dispose();
    }

    private async Task<SendResult> SendToNodesAsync(CollectorMessage message, CollectorPayload payload, CancellationToken cancellationToken)
    {
        var book = _books[message.Channel];
        var plan = book.NextPlan();
        if (plan.EmptyCause is { } empty)
        {
            return SendResult.Retryable(empty);
        }

        string? lastCause = null;
        foreach (var address in plan.Addresses)
        {
            var failuresBefore = book.FailuresOf(address);
            var slot = new CollectorStreamSlot(message.Channel, address, payload.Stored);
            var cause = await TryNodeAsync(new CollectorWrite(slot, payload.Wire), cancellationToken).ConfigureAwait(false);
            CloseIfLeft(message.Channel, address);
            if (cause is null)
            {
                book.Succeeded(address);
                _ports.SentLog?.Add(new SentEventRecord(_ports.Clock.GetUtcNow(), message.Channel, message.Text(MessageIdField), message.EventType, address));
                return SendResult.Sent;
            }

            book.Failed(address, cause, failuresBefore);
            lastCause = cause;
        }

        return SendResult.Retryable(lastCause!);
    }

    /// <summary>노드 하나에 한 번 쓴다. 성공이면 null, 실패면 원인 글자. 어떤 예외든 그 스트림을 버린다(BR-45·BR-52).</summary>
    private async Task<string?> TryNodeAsync(CollectorWrite write, CancellationToken cancellationToken)
    {
        var opened = await StreamForAsync(write, cancellationToken).ConfigureAwait(false);
        if (opened.Stream is not { } stream)
        {
            return opened.Failure;
        }

        using var limit = new CancellationTokenSource(WriteLimit, _ports.Clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await stream.WriteAsync(write.Message, linked.Token).ConfigureAwait(false);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            _streams.Drop(stream);
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception exception)
        {
            _streams.Drop(stream);
            return limit.IsCancellationRequested ? CollectorCause.WriteTimeout : CollectorFailureText.Of(exception);
        }

        if (_limits.CloseAfterWrite(stream.Written))
        {
            _streams.Close(stream);
        }

        return null;
    }

    /// <summary>열린 스트림을 쓰되, 수명이 다했으면 배경에서 닫고 새로 연다(BR-51). 스트림은 그 노드로 첫 이벤트를 보낼 때 연다(BR-43).</summary>
    private async Task<CollectorStreamOpening> StreamForAsync(CollectorWrite write, CancellationToken cancellationToken)
    {
        if (_streams.Find(write.Slot) is { } existing)
        {
            if (!_limits.ReplaceBeforeWrite(existing.OpenedAt, _ports.Clock.GetUtcNow()))
            {
                return new CollectorStreamOpening(existing, null);
            }

            _streams.Close(existing);
        }

        var attempt = await _links.AcquireAsync(write.Slot.Address, cancellationToken).ConfigureAwait(false);
        if (attempt.Lease is not { } lease)
        {
            return new CollectorStreamOpening(null, attempt.Failure);
        }

        var stream = new CollectorStream(write.Slot, lease, _ports.Clock.GetUtcNow());
        _streams.Add(stream);
        return new CollectorStreamOpening(stream, null);
    }

    /// <summary>
    /// 보내는 동안 대상이 바뀌어 이 노드가 빠졌으면, 이 보내기가 연 스트림과 연결을 여기서 닫는다.
    /// 대상 반영(<see cref="UseTargets"/>)의 정리가 이 보내기보다 먼저 지나갔으면 둘이 남기 때문이다(BR-40).
    /// </summary>
    private void CloseIfLeft(CollectorChannel channel, string address)
    {
        bool left;
        lock (_gate)
        {
            left = !_targets[channel].Contains(address, StringComparer.Ordinal);
        }

        if (left)
        {
            CloseLeftNodes(channel);
        }
    }

    /// <summary>남는 노드의 스트림은 그대로 두고, 채널 대상에서 빠진 노드의 스트림과 어느 대상에도 없는 연결을 닫는다.</summary>
    private void CloseLeftNodes(CollectorChannel channel)
    {
        IReadOnlyList<string> channelTargets;
        HashSet<string> targeted;
        lock (_gate)
        {
            channelTargets = _targets[channel];
            targeted = new HashSet<string>(_targets.Values.SelectMany(list => list), StringComparer.Ordinal);
        }

        _streams.CloseOutside(channel, channelTargets);
        _links.RetireExcept(targeted);
    }

    private void UpdateReason(CollectorChannel channel, CollectorChannelBook book)
    {
        if (_ports.Reasons is not { } reasons)
        {
            return;
        }

        var slot = channel == CollectorChannel.Ldap ? StatusReasonSlot.LdapCollector : StatusReasonSlot.RpcCollector;
        lock (_reasonGate)
        {
            // 읽기와 켜고 끄기를 한 번에 하지 않으면, 다른 작업이 성공해 끈 사유를 옛 값으로 다시 켤 수 있다.
            if (book.StatusReason is { } reason)
            {
                reasons.Set(slot, reason);
            }
            else
            {
                reasons.Clear(slot);
            }
        }
    }

    private sealed record CollectorPayload(IMessage Wire, bool Stored);

    private sealed record CollectorWrite(CollectorStreamSlot Slot, IMessage Message);

    private sealed record CollectorStreamOpening(CollectorStream? Stream, string? Failure);
}
