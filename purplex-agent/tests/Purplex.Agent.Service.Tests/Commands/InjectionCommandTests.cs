using Purplex.Agent.Core.Commands;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Commands;
using Purplex.Agent.Service.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Commands;

/// <summary>
/// <c>injection</c> 하위 명령(RPC-002 3.8절). 계약(Service/Commands): <c>InjectionCommand(ConsoleStreams, IProcessInfoPort)</c>와
/// <c>CommandRunner(ConsoleStreams, IRuleDocumentValidator, InjectionCommand)</c>, <c>ExecutionKind.Injection</c>. 명령은 우리 DLL을 <c>purplex-rpc.dll</c>로 고정해 본다(BR-38).
/// </summary>
public sealed class InjectionCommandTests : IDisposable
{
    private readonly CapturedConsole _console = new();
    private readonly FakeProcessInfoPort _port = new(TimeProvider.System);
    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose()
    {
        _console.Dispose();
        _harness.Dispose();
    }

    // Scenario: RPC-002/S-39 종료 코드는 언제나 0이다
    [Theory]
    [Trait("Scenario", "RPC-002/S-39")]
    [InlineData(false)]
    [InlineData(true)]
    public void Run_Injection_ExitCodeIsAlwaysZero(bool listFails)
    {
        if (listFails)
        {
            _port.ListErrorCode = 5;
        }
        else
        {
            _port.Add(1234, "spoolsv.exe", ProbeSamples.Missing());
        }

        var exitCode = RunInjection();

        Assert.Equal(0, exitCode);
    }

    // Scenario: RPC-002/S-56 injection 명령은 우리 DLL을 purplex-rpc.dll로 본다
    [Fact]
    [Trait("Scenario", "RPC-002/S-56")]
    public void Run_Injection_TreatsOnlyPurplexRpcDllAsOurs()
    {
        _port.Add(1234, "spoolsv.exe", ProbeSamples.Readable("rpcrt4.dll", "purplex-rpc.dll"));
        _port.Add(2210, "svchost.exe", ProbeSamples.Readable("rpcrt4.dll", "custom-rpc.dll"));

        RunInjection();

        Assert.Equal("injection: injected=1 missing=1 protected=0 wow64=0 unreadable=0", _console.OutputLines[0]);
    }

    // Scenario: RPC-002/S-40 인수가 더 있으면 잘못된 사용이다
    [Fact]
    [Trait("Scenario", "RPC-002/S-40")]
    public async Task Run_InjectionWithExtraArgument_ExitsWithTwoAndHelpOnStandardError()
    {
        var exitCode = await _harness.RunAsync("injection", "extra");

        Assert.Equal(2, exitCode);
        Assert.Contains("        purplex-agent injection", _harness.Captured.ErrorLines);
        Assert.Empty(_harness.Captured.OutputLines);
    }

    // Scenario: RPC-002/S-41 도움말에 injection 줄이 있다
    [Fact]
    [Trait("Scenario", "RPC-002/S-41")]
    public async Task Help_ListsInjectionUsageAndDescriptionLines()
    {
        var exitCode = await _harness.RunAsync("--help");

        var lines = _harness.Captured.OutputLines.ToList();
        Assert.Equal(0, exitCode);
        var usage = lines.IndexOf("        purplex-agent injection");
        var description = lines.IndexOf("  injection       RPC 프로세스의 DLL 주입 현황을 출력합니다 (언제나 0)");
        Assert.Equal(lines.IndexOf("        purplex-agent --help") + 1, usage);
        // RPC-005 4.5절·BR-48이 injection 설명 줄 바로 다음에 filters 두 줄을 끼우므로 "바로 다음 줄이 설정 인수 줄"이라는 위치 확인은 뺀다.
        // 두 줄이 있다는 시나리오 뜻과 설명 줄이 설정 인수 줄보다 앞이라는 순서는 그대로 확인한다.
        Assert.True(description > usage);
        Assert.True(lines.FindIndex(line => line.StartsWith("  --<키>=<값>", StringComparison.Ordinal)) > description);
    }

    private int RunInjection()
    {
        var runner = new CommandRunner(_console.Streams, new UnusedRuleValidator(), new InjectionCommand(_console.Streams, _port));
        return runner.Run(CommandLineInterpreter.Interpret(["injection"]));
    }
}
