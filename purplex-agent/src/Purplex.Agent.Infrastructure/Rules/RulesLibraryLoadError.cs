using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>DLL을 못 불러오거나 내보내기가 없을 때의 오류 문구를 만드는 유일한 곳(RULE-001 Q13).</summary>
internal static class RulesLibraryLoadError
{
    public static RulesLibraryException Create(string libraryPath, Exception cause) =>
        new($"purplex-rules.dll을 불러올 수 없습니다: {libraryPath} ({cause.Message})", cause);
}
