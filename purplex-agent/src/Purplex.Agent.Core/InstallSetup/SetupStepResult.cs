namespace Purplex.Agent.Core.InstallSetup;

/// <summary>단계 하나가 남기는 기록 줄과 필수 단계 실패 여부. 경고는 실패가 아니다.</summary>
internal sealed record SetupStepResult(IReadOnlyList<string> Lines, bool Failed)
{
    public static SetupStepResult Done(string step, string? detail = null) =>
        new([detail is null ? $"완료: {step}" : $"완료: {step} ({detail})"], false);

    public static SetupStepResult Failure(string step, string reason) => new([$"실패: {step} ({reason})"], true);

    public static SetupStepResult Warning(string step, string reason) => new([$"경고: {step} ({reason})"], false);

    public static SetupStepResult Passthrough(IReadOnlyList<string> lines) => new(lines, false);
}
