namespace Purplex.Agent.Core.InstallSetup;

/// <summary>함수 주소 계산 단계(BR-38~BR-40). 어떤 결과든 종료 코드를 바꾸지 않는다.</summary>
internal sealed class SetupOffsetsStep
{
    private const string ErrorPrefix = "offsets-error: ";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(120);

    private readonly ISetupOffsets _offsets;
    private readonly TimeProvider _clock;

    public SetupOffsetsStep(ISetupOffsets offsets, TimeProvider clock)
    {
        _offsets = offsets;
        _clock = clock;
    }

    public async Task<SetupStepResult> RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _offsets.RunAsync(cancellationToken).WaitAsync(Limit, _clock, cancellationToken).ConfigureAwait(false);
            return result.ExitCode == 0
                ? SetupStepResult.Passthrough(result.Lines)
                : SetupStepResult.Warning(SetupStepNames.OffsetExtraction, CauseOf(result.Lines));
        }
        catch (TimeoutException)
        {
            return SetupStepResult.Warning(SetupStepNames.OffsetExtraction, "120초 안에 끝나지 않았습니다");
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Warning(SetupStepNames.OffsetExtraction, exception.Message);
        }
    }

    private static string CauseOf(IReadOnlyList<string> lines)
    {
        var error = lines.FirstOrDefault(line => line.StartsWith(ErrorPrefix, StringComparison.Ordinal));
        return error is null ? "원인을 알 수 없습니다" : error[ErrorPrefix.Length..];
    }
}
