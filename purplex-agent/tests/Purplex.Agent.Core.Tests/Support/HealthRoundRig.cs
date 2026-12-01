using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 판정 한 번(HEALTH-001 BR-6)을 가짜 시계·프로세스 목록·445 연결·버퍼·WAL 숫자 위에서 돌리는 시험 도구(BR-53).
/// 계약(Core.Health): <c>new HealthCheckRound(HealthRoundInputs, HealthRoundOutputs, HealthRoundReporting).RunAsync(CancellationToken)</c>.
/// 기본: 서비스 모드, 프로세스 목록에 lsass.exe가 있음, 445 연결 성공, LDAP·RPC 보호가 모두 켜짐, 시각 2026-12-01T08:00:00Z.
/// </summary>
public sealed class HealthRoundRig
{
    public HealthRoundRig()
    {
        Clock.SetUtcNow(HealthSamples.StartedAt);
        Reasons = new StatusReasons(Log);
        Processes = new FakeProcessInfoPort(Clock);
        Processes.Add(640, "lsass.exe", new ProcessDetail { CanReceiveRules = false });
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public StatusReasons Reasons { get; }

    public FakeProcessInfoPort Processes { get; }

    public FakePortProbe Port { get; } = new();

    public FakeQueueFullSource LdapBuffer { get; } = new();

    public FakeQueueFullSource RpcBuffer { get; } = new();

    public FakeQueueFailureSource LdapWal { get; } = new();

    public FakeQueueFailureSource RpcWal { get; } = new();

    public RecordingStatusFile File { get; } = new();

    public HealthMetricsBoard Metrics { get; } = new();

    public ScriptedHealthComposer ScriptedComposer { get; } = new();

    /// <summary>시험이 바꾸는 입력. 기본은 위 대역을 모두 쓴다.</summary>
    public HealthRoundInputs? Inputs { get; set; }

    /// <summary>값이 있으면 대역 대신 이것으로 상태 정보를 만든다(실제 만들기를 쓰는 시험).</summary>
    public IAgentHealthComposer? Composer { get; set; }

    public HealthRoundInputs DefaultInputs() => new()
    {
        Processes = Processes,
        Port445 = Port,
        IsService = true,
        LdapBuffer = LdapBuffer,
        RpcBuffer = RpcBuffer,
        LdapWal = LdapWal,
        RpcWal = RpcWal,
    };

    /// <summary>판정을 하나 만든다. 같은 판정 객체로 여러 번 돌려야 잡아 두기와 로그 빈도 제한이 이어진다.</summary>
    public HealthCheckRound Create() => new(
        Inputs ?? DefaultInputs(),
        new HealthRoundOutputs(Composer ?? ScriptedComposer, File, Metrics),
        new HealthRoundReporting(Reasons, Log, Clock));

    /// <summary>시작 시각부터 <paramref name="second"/>초 뒤로 시계를 맞추고 판정한다.</summary>
    public Task RunAt(HealthCheckRound round, int second)
    {
        ArgumentNullException.ThrowIfNull(round);
        Clock.SetUtcNow(HealthSamples.StartedAt.AddSeconds(second));
        return round.RunAsync(CancellationToken.None);
    }

    /// <summary>판정 하나를 만들어 0초에 한 번 돌린다.</summary>
    public async Task<HealthCheckRound> RunOnceAsync()
    {
        var round = Create();
        await RunAt(round, 0);
        return round;
    }

    public string? Reason(StatusReasonSlot slot) => Reasons.Get(slot);

    /// <summary>마지막으로 쓴 상태 파일의 한 키 값(글자).</summary>
    public string LastWritten(string key)
    {
        Assert.NotEmpty(File.Written);
        using var document = JsonDocument.Parse(File.Written[^1]);
        return document.RootElement.GetProperty(key).ToString();
    }
}
