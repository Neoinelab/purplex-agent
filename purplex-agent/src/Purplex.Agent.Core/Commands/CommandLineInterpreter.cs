using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Commands;

/// <summary>인수를 실행 형태로 해석한다. 대소문자를 구분하며 파일·콘솔을 건드리지 않는다.</summary>
public static class CommandLineInterpreter
{
    private const string ValidateCommand = "validate";
    private const string InjectionCommand = "injection";
    private const string FiltersCommand = "filters";
    private const string StatusCommand = "status";
    private const string OffsetsCommand = "offsets";
    private const string SetupCommand = "setup";
    private const string UninstallCommand = "uninstall";
    private const string SetTokenCommand = "set-token";
    private const string CleanDataCommand = "clean-data";

    public static ExecutionPlan Interpret(IReadOnlyList<string> arguments)
    {
        if (arguments.All(IsSettingArgument))
        {
            return ExecutionPlan.Host(arguments);
        }

        var first = arguments[0];
        if (first is "-h" or "--help")
        {
            return ExecutionPlan.Help();
        }

        if (first == ValidateCommand)
        {
            return arguments.Count == 2 ? ExecutionPlan.Validate(arguments[1]) : ExecutionPlan.UsageError();
        }

        if (first == InjectionCommand)
        {
            return arguments.Count == 1 ? ExecutionPlan.Injection() : ExecutionPlan.UsageError();
        }

        if (first == FiltersCommand)
        {
            return InterpretFilters(arguments);
        }

        if (first == StatusCommand)
        {
            return arguments.Count == 1 ? ExecutionPlan.Status() : ExecutionPlan.UsageError();
        }

        if (first == OffsetsCommand)
        {
            return InterpretOffsets(arguments);
        }

        // 설치 프로그램 전용이라 도움말에 없고, 인수 검증은 setup 쪽이 한다.
        if (first == SetupCommand)
        {
            return ExecutionPlan.Setup(arguments.Skip(1).ToList());
        }

        if (first == UninstallCommand)
        {
            return ExecutionPlan.Uninstall(arguments.Skip(1).ToList());
        }

        if (first == SetTokenCommand)
        {
            return ExecutionPlan.SetToken(arguments.Skip(1).ToList());
        }

        if (first == CleanDataCommand)
        {
            return ExecutionPlan.CleanData(arguments.Skip(1).ToList());
        }

        // 설정 인수·명령 혼합이나 '=' 없는 옵션은 잘못된 사용이고, 옵션이 아닌 첫 단어만 모르는 명령이다.
        return first.StartsWith('-') ? ExecutionPlan.UsageError() : ExecutionPlan.Unknown(first);
    }

    private static ExecutionPlan InterpretFilters(IReadOnlyList<string> arguments) => arguments.Count switch
    {
        1 => ExecutionPlan.Filters(),
        2 when arguments[1] == "remove" => ExecutionPlan.FiltersRemove(),
        _ => ExecutionPlan.UsageError(),
    };

    // 이 명령은 설정 파일을 읽지 않으므로(AGT-001 BR-20) 인수가 없으면 설정 키의 기본값을 쓴다.
    private static ExecutionPlan InterpretOffsets(IReadOnlyList<string> arguments) => arguments.Count switch
    {
        1 => ExecutionPlan.Offsets(AgentSettingDefaults.SymbolSearchPath),
        2 when !string.IsNullOrWhiteSpace(arguments[1]) => ExecutionPlan.Offsets(arguments[1]),
        _ => ExecutionPlan.UsageError(),
    };

    /// <summary>"--키=값" 형태. 키가 비어 있으면 설정 인수가 아니다.</summary>
    private static bool IsSettingArgument(string argument)
    {
        var separator = argument.IndexOf('=', StringComparison.Ordinal);
        return argument.StartsWith("--", StringComparison.Ordinal) && separator > 2;
    }
}
