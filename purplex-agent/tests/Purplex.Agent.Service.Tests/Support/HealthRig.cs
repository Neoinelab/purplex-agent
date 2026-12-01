using System.Text.Json;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>판정 시험이 정하는 실행 환경.</summary>
public sealed record HealthRigOptions
{
    public string Mode { get; init; } = "Both";

    /// <summary>Agent 구역 설정(키 이름만).</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// 실제 호스트 조립(<see cref="PortalRig"/>) 위에서 판정 작업을 돌리는 시험 도구(HEALTH-001 BR-53). 시계는 2026-12-01T08:00:00Z에서 시작한다.
/// 445 연결과 지표 HTTP 수신은 <see cref="StartPathRig"/>의 Fake(<c>Port445</c>, <c>MetricsListener</c>)이고, 상태 파일은 실제 파일
/// <c>&lt;ProgramData&gt;\agent-status.json</c>이다. 기대하는 조립: 서비스 모드 호스트가 시작하면 판정 작업이 바로 한 번, 그 뒤 주기마다 판정한다.
/// </summary>
public sealed class HealthRig : IDisposable
{
    public HealthRig(HealthRigOptions? options = null)
    {
        options ??= new HealthRigOptions();
        Portal = new PortalRig(new PortalRigOptions
        {
            Mode = options.Mode,
            Settings = options.Settings,
            StartAt = HealthSamples.StartedAt,
            Customize = _ => { },
        });
    }

    public PortalRig Portal { get; }

    public StartPathRig Host => Portal.Host;

    public string StatusFilePath => Path.Combine(Host.ProgramData, "agent-status.json");

    public Task StartAsync() => Portal.StartAsync();

    public void AdvanceSeconds(double seconds) => Portal.AdvanceSeconds(seconds);

    /// <summary>상태 파일을 읽는다. 아직 없거나 쓰는 중이라 읽지 못하면 null.</summary>
    public JsonElement? ReadStatus()
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(StatusFilePath));
            return document.RootElement.Clone();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public string? ReadText(string key) => ReadStatus() is { } root ? root.GetProperty(key).ToString() : null;

    /// <summary>상태 파일의 timestamp가 이 값이 될 때까지 기다린다.</summary>
    public bool WaitForTimestamp(string timestamp) => PortalRig.WaitUntil(() => ReadText("timestamp") == timestamp);

    public void Dispose() => Portal.Dispose();
}
