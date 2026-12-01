using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.Health;

/// <summary>판정이 읽는 입력. 꺼진 보호의 버퍼와 WAL은 null이다.</summary>
public sealed record HealthRoundInputs
{
    public required IProcessInfoPort Processes { get; init; }

    public required ILoopbackPortProbe Port445 { get; init; }

    public required bool IsService { get; init; }

    public IQueueFullSource? LdapBuffer { get; init; }

    public IQueueFullSource? RpcBuffer { get; init; }

    public IQueueFailureSource? LdapWal { get; init; }

    public IQueueFailureSource? RpcWal { get; init; }
}

/// <summary>판정 결과가 가는 곳 셋.</summary>
public sealed record HealthRoundOutputs(IAgentHealthComposer Info, IAgentStatusFile File, HealthMetricsBoard Metrics);

/// <summary>사유 모음, 로그, 시계.</summary>
public sealed record HealthRoundReporting(StatusReasons Reasons, IAgentLog Log, TimeProvider Clock);

/// <summary>
/// 상태 판정 한 번(BR-6). 같은 객체로 여러 번 돌려야 잡아 두기와 로그 빈도 제한이 이어진다.
/// 한 단계의 예외는 H7만 남기고 호출한 쪽에 던지지 않는다(보호와 이벤트 처리에 영향을 주지 않음).
/// </summary>
public sealed class HealthCheckRound
{
    private readonly HealthRoundInputs _inputs;
    private readonly HealthRoundOutputs _outputs;
    private readonly HealthRoundReporting _reporting;
    private readonly HealthCheckLog _log;
    private readonly HealthServiceChecks _checks;
    private readonly HealthLatches _latches;

    public HealthCheckRound(HealthRoundInputs inputs, HealthRoundOutputs outputs, HealthRoundReporting reporting)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(outputs);
        ArgumentNullException.ThrowIfNull(reporting);
        _inputs = inputs;
        _outputs = outputs;
        _reporting = reporting;
        _log = new HealthCheckLog(reporting.Log, reporting.Clock);
        _checks = new HealthServiceChecks(inputs, reporting.Reasons, _log);
        _latches = new HealthLatches(inputs, reporting.Reasons);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (_inputs.IsService)
            {
                await _checks.RunAsync(cancellationToken).ConfigureAwait(false);
            }

            _latches.Apply();
            var health = _outputs.Info.Compose(_reporting.Clock.GetUtcNow(), _reporting.Reasons.Current);
            WriteFile(health);
            _outputs.Metrics.Update(health);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.RoundFailed(exception);
        }
    }

    // 쓰기 실패는 사유를 켜지 않고 지표 갱신도 막지 않는다(BR-30).
    private void WriteFile(AgentHealth health)
    {
        try
        {
            using var content = new MemoryStream(AgentHealthDocument.Write(health));
            _outputs.File.Replace(content);
            _log.FileWritten();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.FileFailed(_outputs.File.Path, exception);
        }
    }
}
