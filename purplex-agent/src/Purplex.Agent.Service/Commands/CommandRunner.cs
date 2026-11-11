using Purplex.Agent.Core.Commands;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Commands;

/// <summary>validate·도움말·사용 오류를 표준 출력·오류와 종료 코드로 끝낸다. 설정 파일과 로그 파일은 건드리지 않는다(BR-20).</summary>
public sealed class CommandRunner
{
    private readonly ConsoleStreams _console;
    private readonly IRuleDocumentValidator _validator;
    private readonly InjectionCommand _injection;

    public CommandRunner(ConsoleStreams console, IRuleDocumentValidator validator, InjectionCommand injection)
    {
        _console = console;
        _validator = validator;
        _injection = injection;
    }

    public int Run(ExecutionPlan plan) => plan.Kind switch
    {
        ExecutionKind.Help => WriteHelp(_console.Output),
        ExecutionKind.Validate => Validate(plan.FilePath!),
        ExecutionKind.Injection => _injection.Run(),
        ExecutionKind.UnknownCommand => RejectUnknown(plan.UnknownCommand!),
        _ => WriteUsageError(),
    };

    private int Validate(string path)
    {
        byte[] document;
        try
        {
            document = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            _console.Error.WriteLine($"파일을 읽을 수 없습니다: {path} ({ex.Message})");
            return ExitCodes.UsageError;
        }

        try
        {
            var result = _validator.Validate(document, RuleKind.Any);
            return Report(path, result);
        }
        catch (RulesLibraryException ex)
        {
            _console.Error.WriteLine(ex.Message);
            return ExitCodes.RulesLibraryError;
        }
    }

    private int Report(string path, RuleValidationResult result)
    {
        if (result.Accepted)
        {
            _console.Output.WriteLine($"통과: {path}");
            foreach (var warning in result.Warnings)
            {
                _console.Output.WriteLine($"  경고: {warning}");
            }

            return ExitCodes.Success;
        }

        _console.Output.WriteLine($"거부: {path}");
        foreach (var error in result.Errors)
        {
            _console.Output.WriteLine($"  - {error}");
        }

        return ExitCodes.Rejected;
    }

    private int RejectUnknown(string command)
    {
        _console.Error.WriteLine($"알 수 없는 명령입니다: {command}");
        return WriteHelp(_console.Error, ExitCodes.UsageError);
    }

    private int WriteUsageError() => WriteHelp(_console.Error, ExitCodes.UsageError);

    private static int WriteHelp(TextWriter writer, int exitCode = ExitCodes.Success)
    {
        foreach (var line in HelpText.Lines)
        {
            writer.WriteLine(line);
        }

        return exitCode;
    }
}
