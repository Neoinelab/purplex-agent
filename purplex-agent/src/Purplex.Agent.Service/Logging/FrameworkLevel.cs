using Serilog.Core;
using Serilog.Events;

namespace Purplex.Agent.Service.Logging;

/// <summary>
/// 프레임워크 범주(<c>Microsoft</c>, <c>System</c>으로 시작하는 범주)의 줄은 새 수준과 Warning 중 높은 쪽 이상만 쓴다(AGT-001 BR-33).
/// 범주별 수준 덮어쓰기는 범주를 붙여 만든 하위 로거에만 걸려 줄을 직접 넘겨받는 경로에서는 빠지므로, 줄 하나하나를 거르는 필터로 같은 규칙을 적용한다.
/// </summary>
internal static class FrameworkLevel
{
    public static bool Allows(LogEvent logEvent, LoggingLevelSwitch framework) =>
        !IsFramework(logEvent) || logEvent.Level >= framework.MinimumLevel;

    private static bool IsFramework(LogEvent logEvent) =>
        logEvent.Properties.TryGetValue(Constants.SourceContextPropertyName, out var value)
        && value is ScalarValue { Value: string source }
        && (IsUnder(source, "Microsoft") || IsUnder(source, "System"));

    private static bool IsUnder(string source, string root) =>
        source == root || source.StartsWith(root + ".", StringComparison.Ordinal);
}
