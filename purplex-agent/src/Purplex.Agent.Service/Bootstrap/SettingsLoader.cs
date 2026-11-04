using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>환경과 명령줄에서 설정 계층을 읽어 Core의 검증을 거친 결과로 만든다. 검증 규칙은 Core가 갖는다.</summary>
public static class SettingsLoader
{
    public static LoadedSettings Load(ExecutionEnvironment environment, IReadOnlyList<string> commandLineArguments)
    {
        var layer = EnvironmentLayer.From(environment.EnvironmentVariables);
        var profile = AgentProfileParser.Parse(layer.ProfileValue);
        var sources = new ConfigurationSources
        {
            ApplicationDirectory = environment.ApplicationDirectory,
            ProfileName = profile.Profile?.ToString(),
            EnvironmentValues = layer.Values,
            CommandLineArguments = commandLineArguments,
        };

        IReadOnlyDictionary<string, string?> values;
        try
        {
            values = ConfigurationFlattener.Flatten(sources);
        }
        catch (ConfigurationReadException ex)
        {
            return Failure(profile, $"설정 오류: {ex.Message}");
        }

        return Combine(profile, values, ContextOf(environment));
    }

    private static LoadedSettings Combine(ProfileParseResult profile, IReadOnlyDictionary<string, string?> values, SettingsContext context)
    {
        var created = AgentSettingsFactory.Create(values, context);
        var errors = profile.Error is null ? created.Errors : [profile.Error, .. created.Errors];
        var settings = errors.Count == 0 ? created.Settings : null;
        return new LoadedSettings
        {
            Settings = settings,
            Profile = profile.Profile,
            Errors = errors,
            UnknownKeys = created.UnknownKeys,
            LogPath = settings?.LogPath ?? AgentSettingsFactory.ResolveLogPath(values, context),
        };
    }

    private static LoadedSettings Failure(ProfileParseResult profile, string error) => new()
    {
        Profile = profile.Profile,
        Errors = profile.Error is null ? [error] : [profile.Error, error],
        UnknownKeys = [],
    };

    private static SettingsContext ContextOf(ExecutionEnvironment environment) => new()
    {
        ProgramDataDirectory = environment.ProgramDataDirectory,
        ProgramFilesDirectory = environment.ApplicationDirectory,
        MachineName = environment.MachineName,
    };
}
