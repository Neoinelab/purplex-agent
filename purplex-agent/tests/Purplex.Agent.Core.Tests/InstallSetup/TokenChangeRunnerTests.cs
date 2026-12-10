using System.Text;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>set-token 명령(INS-002 BR-60·BR-61).</summary>
public sealed class TokenChangeRunnerTests
{
    private const string Token = "tok-INS002-new";

    private readonly MemorySetupFiles _files = new();
    private readonly FakeMachineProtector _protector = new();
    private readonly FakeRestarter _service = new();

    private SetupOutcome Run(params string[] arguments) =>
        new TokenChangeRunner(
            SetupSamples.FakePaths,
            new SetupPorts { Files = _files, Security = new FakeSetupSecurity(), Protector = _protector, Offsets = new FakeSetupOffsets(), Settings = new FakeInstallSettings(), ServiceEnvironment = new FakeServiceEnvironment() },
            _service).Run(arguments);

    // Scenario: INS-002/S-47 새 토큰을 저장하고 돌고 있는 서비스를 다시 시작한다
    [Fact]
    [Trait("Scenario", "INS-002/S-47")]
    public void Run_ValidToken_SavesAndRestarts()
    {
        var outcome = Run("PORTAL_TOKEN=" + Token);

        Assert.Equal(0, outcome.ExitCode);
        Assert.Equal(Encoding.UTF8.GetBytes(Token), Assert.Single(_protector.Calls).Data);
        Assert.Equal(1, _service.Calls);
        Assert.Equal(["완료: 포털 토큰", "완료: 서비스 다시 시작", "종료 코드 0"], outcome.Lines);
        Assert.DoesNotContain(Token, _files.TextOf(SetupSamples.DataPath("token-change.log")), StringComparison.Ordinal);
    }

    // Scenario: INS-002/S-48 틀린 인수는 아무것도 바꾸지 않는다
    [Theory]
    [Trait("Scenario", "INS-002/S-48")]
    [InlineData(2)]
    [InlineData(2, "TOKEN=abc")]
    [InlineData(2, "PORTAL_TOKEN=abc", "x")]
    [InlineData(1, "PORTAL_TOKEN=")]
    [InlineData(1, "PORTAL_TOKEN=a b")]
    public void Run_BadArguments_ChangesNothing(int code, params string[] arguments)
    {
        var outcome = Run(arguments);

        Assert.Equal(code, outcome.ExitCode);
        Assert.Empty(_protector.Calls);
        Assert.Empty(_files.Files);
        Assert.Equal(0, _service.Calls);
    }

    // Scenario: INS-002/S-49 멈춰 있는 서비스는 시작하지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-49")]
    public void Run_ServiceStopped_SavesWithoutRestartLine()
    {
        _service.Result = ServiceRestartResult.NotRunning;

        var outcome = Run("PORTAL_TOKEN=" + Token);

        Assert.Equal(0, outcome.ExitCode);
        Assert.Equal(["완료: 포털 토큰", "경고: 서비스 다시 시작 (서비스가 돌고 있지 않습니다)", "종료 코드 0"], outcome.Lines);
    }

    // Scenario: INS-002/S-50 다시 시작에 실패하면 종료 코드 3이다
    [Fact]
    [Trait("Scenario", "INS-002/S-50")]
    public void Run_RestartFails_ExitsThree()
    {
        _service.Failure = new TimeoutException("시간 초과");

        var outcome = Run("PORTAL_TOKEN=" + Token);

        Assert.Equal(3, outcome.ExitCode);
        Assert.Contains("실패: 서비스 다시 시작 (시간 초과)", outcome.Lines);
        Assert.DoesNotContain(outcome.Lines, line => line.Contains(Token, StringComparison.Ordinal));
    }

    private sealed class FakeRestarter : IAgentServiceRestarter
    {
        public int Calls { get; private set; }

        public ServiceRestartResult Result { get; set; } = ServiceRestartResult.Restarted;

        public Exception? Failure { get; set; }

        public ServiceRestartResult Restart()
        {
            Calls++;
            return Failure is null ? Result : throw Failure;
        }
    }
}
