using Microsoft.Extensions.Configuration;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// appsettings.json → appsettings.{프로필}.json → appsettings.override.json → 환경 변수 → 명령줄 순으로 겹쳐
/// 평탄화한 구성 이름(Agent:LogLevel)으로 돌려준다. 이 다섯 밖의 출처는 더하지 않는다(BR-22).
/// </summary>
internal static class ConfigurationFlattener
{
    public static IReadOnlyDictionary<string, string?> Flatten(ConfigurationSources sources)
    {
        var builder = new ConfigurationBuilder();
        AddOptionalFile(builder, sources.ApplicationDirectory, "appsettings.json");
        if (sources.ProfileName is not null)
        {
            AddOptionalFile(builder, sources.ApplicationDirectory, $"appsettings.{sources.ProfileName}.json");
        }

        AddOptionalFile(builder, sources.ApplicationDirectory, "appsettings.override.json");
        builder.AddInMemoryCollection(sources.EnvironmentValues);
        builder.AddCommandLine(sources.CommandLineArguments.ToArray());

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in builder.Build().AsEnumerable())
        {
            values[key] = value;
        }

        return values;
    }

    // 열기·읽기·파싱 실패를 파일 단위로 잡아 경로만 전한다. 프레임워크 JSON 공급자는 열기 실패를 감싸지 않는다.
    private static void AddOptionalFile(ConfigurationBuilder builder, string directory, string fileName)
    {
        var path = Path.GetFullPath(Path.Combine(directory, fileName));
        try
        {
            if (!File.Exists(path))
            {
                return;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            builder.Add(PreparsedJsonProvider.Parse(stream).AsSource());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or InvalidDataException or System.Text.Json.JsonException)
        {
            throw new ConfigurationReadException(path, ex);
        }
    }
}
