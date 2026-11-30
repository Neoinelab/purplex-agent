using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>M12·M14·M15의 "되돌림 결과" 글자(4.3절 표 아래).</summary>
internal static class RuleRestoreText
{
    public static string FromNotes(IReadOnlyList<string> notes)
    {
        var fileLost = notes.Contains(ApplyOutcome.FileNotRestored);
        var memoryLost = notes.Contains(ApplyOutcome.MemoryNotRestored);
        return (fileLost, memoryLost) switch
        {
            (false, false) => "규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다",
            (true, false) => "공유 메모리는 되돌렸지만 규칙 파일은 되돌리지 못했습니다",
            (false, true) => "규칙 파일은 되돌렸지만 공유 메모리는 되돌리지 못했습니다",
            _ => "규칙 파일과 공유 메모리를 되돌리지 못했습니다",
        };
    }

    public static string FileOnly(bool fileRestored) =>
        fileRestored ? "규칙 파일을 이전 파일로 되돌렸습니다" : "규칙 파일을 되돌리지 못했습니다";
}
