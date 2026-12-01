using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.WindowsLog;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Logging;

/// <summary>
/// 실행 중에 로그 수준을 바꿔도 Windows 이벤트 로그에는 주 로그에 실제로 남는 경고만 복사되는가(PIPE-001 BR-61).
/// 실제 로그 파일 세션(AgentLogOpener)의 수준 제어와 운영 조립(EventOutputWiring)을 쓰고, OS 경계만 가짜 Windows 이벤트 로그로 바꾼다.
/// </summary>
public sealed class EventLogCopyLevelTests : IAsyncDisposable
{
    private const string WarningText = "시험 경고 문구";
    private const string MarkerText = "표지 오류 문구";

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();
    private readonly TempFolder _logFolder = new();
    private readonly CapturedConsole _console = new();
    private readonly FakeWindowsEventLog _target = new();
    private readonly AgentLogSession _session;
    private readonly ServiceProvider _provider;
    private readonly WindowsEventLogLifetime _lifetime;

    public EventLogCopyLevelTests()
    {
        // Given WriteToEventLog true, LogLevel Error, 가짜 Windows 이벤트 로그.
        _session = new AgentLogOpener(_console.Streams, TimeProvider.System).Open(_logFolder.PathOf("agent-.log"), AgentLogLevel.Error);
        var context = new SettingsContext
        {
            ProgramDataDirectory = _harness.ProgramDataDirectory,
            ProgramFilesDirectory = _harness.ApplicationDirectory,
            MachineName = "DC01",
        };
        var values = new Dictionary<string, string?>
        {
            [SettingKeys.Prefix + SettingKeys.LogLevel] = "Error",
            [SettingKeys.Prefix + SettingKeys.WriteToEventLog] = "true",
        };
        var services = new ServiceCollection();
        services.AddSingleton(AgentSettingsFactory.Create(values, context).Settings!);
        services.AddSingleton<IWindowsEventLog>(_target);
        // 호스트처럼 열린 로그 세션의 수준 제어를 먼저 넘긴다.
        services.AddSingleton(_session.LevelControl);
        EventOutputWiring.AddAgentLog(services, _session.Logger);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        _lifetime = _provider.GetRequiredService<WindowsEventLogLifetime>();
        _lifetime.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    private IAgentLog Log => _provider.GetRequiredService<IAgentLog>();

    private ILogLevelControl Level => _provider.GetRequiredService<ILogLevelControl>();

    // Scenario: PIPE-001/S-54 주 로그의 수준에 따라 항목 종류와 ID가 정해진다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-54")]
    public void LevelError_Warning_IsNotCopied()
    {
        // When
        Log.Warning(WarningText);

        // Then
        Assert.Empty(WarningsCopiedBeforeMarker());
    }

    // Scenario: PIPE-001/S-80 실행 중 로그 수준을 바꾸면 그 뒤의 경고부터 새 수준을 따른다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-80")]
    public void LevelLoweredToWarningWhileRunning_Warning_IsCopiedAs1001()
    {
        // Given 실행 중에 수준을 Warning으로 낮춘다(포털 log_level_change와 같은 경로).
        Level.Apply(AgentLogLevel.Warning);

        // When
        Log.Warning(WarningText);

        // Then
        Assert.Equal([new EventLogEntry(EventLogEntryKind.Warning, 1001, WarningText)], WarningsCopiedBeforeMarker());
    }

    // Scenario: PIPE-001/S-80 실행 중 로그 수준을 바꾸면 그 뒤의 경고부터 새 수준을 따른다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-80")]
    public void LevelRaisedBackToErrorWhileRunning_Warning_IsNotCopied()
    {
        // Given 낮췄다가 다시 Error로 올린다.
        Level.Apply(AgentLogLevel.Warning);
        Level.Apply(AgentLogLevel.Error);

        // When
        Log.Warning(WarningText);

        // Then
        Assert.Empty(WarningsCopiedBeforeMarker());
    }

    public async ValueTask DisposeAsync()
    {
        await _lifetime.StopAsync(CancellationToken.None);
        await _provider.DisposeAsync();
        _session.Dispose();
        _console.Dispose();
        _logFolder.Dispose();
        _harness.Dispose();
    }

    /// <summary>
    /// 오류는 수준과 관계없이 늘 복사되므로 표지 오류를 하나 남기고 그것이 쓰일 때까지 기다린다.
    /// 대기열은 넣은 차례대로 쓰므로 표지 앞의 항목이 시험 경고에서 나온 전부다.
    /// </summary>
    private IReadOnlyList<EventLogEntry> WarningsCopiedBeforeMarker()
    {
        Log.Error(MarkerText);
        Assert.True(
            SpinWait.SpinUntil(() => _target.Written.Any(written => written.Entry.Message == MarkerText), TimeSpan.FromSeconds(10)),
            "표지 오류가 Windows 이벤트 로그에 쓰이지 않았습니다");
        return [.. _target.Written.Select(written => written.Entry).TakeWhile(entry => entry.Message != MarkerText)];
    }
}
