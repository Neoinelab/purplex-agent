using System.Text;

namespace Purplex.Agent.Core.InstallSetup;

/// <summary>
/// setup 명령의 단계 실행과 기록(INS-002 BR-41~BR-45, INS-003 BR-48). 판정은 계획기와 단계 클래스가 하고 여기서는 순서와 종료 코드만 정한다.
/// </summary>
public sealed class SetupRunner
{
    private const int StepFailureCode = 3;
    private const string LogFileName = "install-setup.log";

    private readonly SetupPaths _paths;
    private readonly ISetupFiles _files;
    private readonly SetupFolderSteps _folders;
    private readonly SetupFileSteps _fileSteps;
    private readonly SetupOffsetsStep _offsets;
    private readonly SetupRegistrySteps _registry;

    public SetupRunner(SetupPaths paths, SetupPorts ports, TimeProvider timeProvider)
    {
        _paths = paths;
        _files = ports.Files;
        _folders = new SetupFolderSteps(paths, ports.Security);
        _fileSteps = new SetupFileSteps(paths, ports.Files, new PortalTokenFileWriter(ports.Protector, ports.Files));
        _offsets = new SetupOffsetsStep(ports.Offsets, timeProvider);
        _registry = new SetupRegistrySteps(ports.Settings, ports.ServiceEnvironment);
    }

    public async Task<SetupOutcome> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        // 사용 오류는 아무것도 건드리기 전에 가린다. 값 검증은 데이터 폴더를 확인하고 기억한 값을 읽은 뒤에 한다.
        if (SetupArguments.Split(arguments).UsageLine is { } usage)
        {
            return SetupOutcome.UsageError([usage]);
        }

        var lines = new List<string>();
        var data = _folders.DataFolder();
        lines.AddRange(data.Lines);
        if (data.Failed)
        {
            return Finish(lines, StepFailureCode, writeLog: false);
        }

        var previous = _registry.ReadPrevious();
        var plan = SetupPlanner.Plan(arguments, _paths, previous.Values);
        lines.AddRange(previous.Warning?.Lines ?? plan.PreviousInputLines);
        if (plan.Options is not { } options)
        {
            lines.AddRange(plan.ErrorLines);
            return Finish(lines, plan.ExitCode, writeLog: true);
        }

        var code = RunRequiredSteps(plan, options, lines);
        if (code == 0)
        {
            lines.AddRange(_registry.SaveInputs(plan.InputStorage).Lines);
            lines.AddRange(_folders.SymbolCache().Lines);
            if (options.RunOffsetExtraction)
            {
                lines.AddRange((await _offsets.RunAsync(cancellationToken).ConfigureAwait(false)).Lines);
            }
        }

        return Finish(lines, code, writeLog: true);
    }

    // 필수 단계가 하나 실패하면 뒤 단계는 건드리지 않는다.
    private int RunRequiredSteps(SetupPlan plan, SetupOptions options, List<string> lines)
    {
        Func<SetupStepResult>[] steps =
        [
            () => _fileSteps.OverrideFile(options),
            () => _fileSteps.Token(options),
            _fileSteps.RuleFiles,
            () => _fileSteps.CertificateFolder(plan),
            () => _registry.ServiceEnvironment(options),
        ];
        foreach (var step in steps)
        {
            var result = step();
            lines.AddRange(result.Lines);
            if (result.Failed)
            {
                return StepFailureCode;
            }
        }

        return 0;
    }

    private SetupOutcome Finish(List<string> lines, int exitCode, bool writeLog)
    {
        lines.Add($"종료 코드 {exitCode}");
        if (writeLog)
        {
            TryWriteLog(lines);
        }

        return new SetupOutcome(exitCode, lines, []);
    }

    // 기록 파일을 못 써도 설치 결과는 바뀌지 않는다(표준 출력에는 같은 줄이 있다).
    private void TryWriteLog(List<string> lines)
    {
        try
        {
            var text = string.Join("\r\n", lines) + "\r\n";
            _files.ReplaceFile(Path.Combine(_paths.ProgramDataDirectory, LogFileName), new UTF8Encoding(false).GetBytes(text));
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            _ = exception;
        }
    }
}
