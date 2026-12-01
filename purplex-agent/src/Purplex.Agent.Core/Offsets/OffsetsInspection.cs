using System.Globalization;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Offsets;

/// <summary>함수 위치를 export 표와 심볼로 찾은 수.</summary>
public sealed record OffsetsCounts(int Export, int Symbol);

/// <summary>
/// 함수 위치 계산 한 번의 결과. 16개를 모두 찾았으면 <see cref="Offsets"/>가 있고, 아니면 null이다.
/// <see cref="ReadError"/>는 파일을 읽지 못한 원인(예외 메시지)이다.
/// </summary>
public sealed record OffsetsInspection(string FilePath, HookOffsets? Offsets, OffsetsCounts Counts, IReadOnlyList<string> MissingKeys)
{
    public string? ReadError { get; init; }
}

/// <summary>offsets 명령의 표준 출력 줄과 종료 코드(HEALTH-001 4.4절).</summary>
public sealed record OffsetsOutputResult(IReadOnlyList<string> Lines, int ExitCode);

/// <summary>계산 결과를 4.4절 글자로 바꾼다. 서비스 로그와 같은 원인 글자를 쓴다.</summary>
public static class OffsetsOutput
{
    public static OffsetsOutputResult Render(OffsetsInspection inspection)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        if (inspection.Offsets is { } offsets)
        {
            var lines = new List<string>
            {
                $"offsets: file={inspection.FilePath} export={Number(inspection.Counts.Export)} symbol={Number(inspection.Counts.Symbol)}",
            };
            lines.AddRange(HookOffsets.KeyNames.Zip(offsets.Values, (key, value) => $"{key}={value.ToString(CultureInfo.InvariantCulture)}"));
            return new OffsetsOutputResult(lines, 0);
        }

        // 파일을 읽지 못하면 모든 키가 빠지지만 출력은 읽지 못했다는 한 줄만 쓴다.
        var error = inspection.ReadError is { } read
            ? "offsets-error: " + OffsetsFailureTexts.ReadFailed(inspection.FilePath, read)
            : "offsets-error: " + OffsetsFailureTexts.NotFound(inspection.MissingKeys);
        return new OffsetsOutputResult([error], 1);
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
