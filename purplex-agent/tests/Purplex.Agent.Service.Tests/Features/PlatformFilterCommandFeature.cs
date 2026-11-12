using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 운영자는 filters 명령으로 우리 필터를 보고 filters remove로 모두 지운다. 실제 명령 실행 경로(AgentProgram)를 돌리고 Windows 필터 엔진만 Fake로 바꾼다.
/// 계약: <c>new AgentProgram(environment, streams, Action&lt;IServiceCollection&gt; portOverrides)</c>가 조립 뒤 등록을 덮고, 종료 코드 4는 <c>ExitCodes.PlatformFilterError</c>다.
/// </summary>
public sealed class PlatformFilterCommandFeature : IDisposable
{
    private const uint CommitRejected = 0x80320002;

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();
    private readonly FakePlatformFilterEngine _engine = new();

    public void Dispose() => _harness.Dispose();

    // Scenario: RPC-005/S-33 filters는 Windows에 있는 우리 필터만 정해진 형식으로 출력한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-33")]
    public async Task Filters_PrintsOnlyOurFiltersInSpecFormatWithoutReadingSettingsOrWritingLogs()
    {
        // Given
        _engine.WithOwn(PlatformFilterPlanner.Create(PlatformFilterRig.B3CanonicalBytes(), windowsAcceptsOpnum: true))
            .WithForeignFilter("다른 제품의 필터");
        _harness.EnvironmentVariables["PURPLEX_Agent__ProtectionMode"] = "이 값은 설정을 읽으면 오류가 된다";
        // When
        var exitCode = await WhenRun("filters");
        // Then
        Assert.Equal(0, exitCode);
        Assert.Equal(["filters: provider=yes sublayer=yes decision=3 audit=3", .. PlatformFilterRig.B3Lines], _harness.Captured.OutputLines);
        Assert.DoesNotContain("다른 제품의 필터", _harness.Captured.OutputText, StringComparison.Ordinal);
        Assert.Empty(_harness.Captured.ErrorLines);
        Assert.Empty(Directory.GetFiles(_harness.Workspace.Root, "*", SearchOption.AllDirectories));
    }

    // Scenario: RPC-005/S-34 우리 객체가 하나도 없으면 머리줄만 출력한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-34")]
    public async Task Filters_NoOwnObjects_PrintsOnlyHeaderLine()
    {
        // Given
        _engine.WithForeignFilter();
        // When
        var exitCode = await WhenRun("filters");
        // Then
        Assert.Equal(0, exitCode);
        Assert.Equal(["filters: provider=no sublayer=no decision=0 audit=0"], _harness.Captured.OutputLines);
    }

    // Scenario: RPC-005/S-35 권한이 없으면 표준 오류에 관리자 권한 안내를 쓰고 종료 코드 4로 끝낸다
    [Theory]
    [Trait("Scenario", "RPC-005/S-35")]
    [InlineData("0x00000005")]
    [InlineData("0x80070005")]
    public async Task Filters_AccessDenied_WritesAdminHintToStandardErrorAndExitsWithFour(string code)
    {
        // Given
        _engine.FailAt(PlatformFilterStep.ReadFilters, Convert.ToUInt32(code[2..], 16));
        // When
        var exitCode = await WhenRun("filters");
        // Then
        Assert.Equal(["Windows 필터 엔진을 쓸 권한이 없습니다. 관리자 권한으로 실행하세요 (오류 " + code + ")"], _harness.Captured.ErrorLines);
        Assert.Empty(_harness.Captured.OutputLines);
        Assert.Equal(4, exitCode);
    }

    // Scenario: RPC-005/S-36 filters remove는 우리 필터와 하위 계층과 공급자를 한 트랜잭션으로 지운다
    [Fact]
    [Trait("Scenario", "RPC-005/S-36")]
    public async Task FiltersRemove_RemovesOurFiltersSublayerAndProviderInOneTransaction()
    {
        // Given
        _engine.WithOwn(PlatformFilterPlanner.Create(PlatformFilterRig.B3CanonicalBytes(), windowsAcceptsOpnum: true))
            .WithForeignFilter();
        var foreignBefore = _engine.ForeignFilters;
        // When
        var exitCode = await WhenRun("filters", "remove");
        // Then
        Assert.Equal(["filters-removed: decision=3 audit=3 sublayer=yes provider=yes"], _harness.Captured.OutputLines);
        Assert.Equal(0, exitCode);
        Assert.Single(_engine.CommittedTransactions);
        Assert.Empty(_engine.OwnLines);
        Assert.False(_engine.SublayerExists);
        Assert.False(_engine.ProviderExists);
        Assert.Equal(foreignBefore, _engine.ForeignFilters);
    }

    // Scenario: RPC-005/S-37 filters remove가 실패하면 아무것도 지우지 않고 종료 코드 4로 끝낸다
    [Fact]
    [Trait("Scenario", "RPC-005/S-37")]
    public async Task FiltersRemove_CommitFails_ChangesNothingAndExitsWithFour()
    {
        // Given
        _engine.WithOwn(PlatformFilterPlanner.Create(PlatformFilterRig.B3CanonicalBytes(), windowsAcceptsOpnum: true));
        _engine.FailAt(PlatformFilterStep.Commit, CommitRejected);
        // When
        var exitCode = await WhenRun("filters", "remove");
        // Then
        Assert.Equal(["Windows 필터 엔진 오류: 커밋 (오류 0x80320002)"], _harness.Captured.ErrorLines);
        Assert.Empty(_harness.Captured.OutputLines);
        Assert.Equal(4, exitCode);
        Assert.Equal(PlatformFilterRig.B3Lines, _engine.OwnLines);
    }

    // Scenario: RPC-005/S-38 filters 뒤의 인수가 잘못되면 도움말과 함께 종료 코드 2로 끝낸다
    [Theory]
    [Trait("Scenario", "RPC-005/S-38")]
    [InlineData("filters clear")]
    [InlineData("filters remove now")]
    [InlineData("filters --all")]
    public async Task Filters_BadArguments_PrintsHelpAndExitsWithTwoWithoutOpeningEngine(string commandLine)
    {
        // Given
        _engine.WithOwn(PlatformFilterPlanner.Create(PlatformFilterRig.B3CanonicalBytes(), windowsAcceptsOpnum: true));
        // When
        var exitCode = await WhenRun(commandLine.Split(' '));
        // Then
        Assert.Equal(2, exitCode);
        Assert.Contains("        purplex-agent filters [remove]", _harness.Captured.ErrorLines);
        Assert.Equal(0, _engine.SessionsOpened);
    }

    // Scenario: RPC-005/S-39 도움말에 두 명령이 정해진 줄로 있다
    [Fact]
    [Trait("Scenario", "RPC-005/S-39")]
    public async Task Help_ListsFiltersUsageAndDescriptionLinesRightAfterInjection()
    {
        // Given
        // When
        var exitCode = await _harness.RunAsync("--help");
        // Then
        var lines = _harness.Captured.OutputLines.ToList();
        Assert.Equal(0, exitCode);
        var usage = lines.IndexOf("        purplex-agent filters [remove]");
        Assert.Equal(lines.IndexOf("        purplex-agent injection") + 1, usage);
        var injection = lines.IndexOf("  injection       RPC 프로세스의 DLL 주입 현황을 출력합니다 (언제나 0)");
        Assert.Equal("  filters         이 에이전트가 만든 Windows 내장 RPC 필터를 출력합니다 (성공 0, 필터 엔진 오류 4)", lines[injection + 1]);
        Assert.Equal("  filters remove  이 에이전트가 만든 Windows 내장 RPC 필터를 모두 지웁니다 (성공 0, 필터 엔진 오류 4)", lines[injection + 2]);
    }

    private Task<int> WhenRun(params string[] arguments) =>
        _harness.RunWithServicesAsync(services => services.AddSingleton<IPlatformFilterEngine>(_engine), arguments);
}
