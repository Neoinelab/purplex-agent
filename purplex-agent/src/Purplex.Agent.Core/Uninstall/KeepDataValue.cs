namespace Purplex.Agent.Core.Uninstall;

/// <summary>KEEP_DATA를 읽은 결과. 알 수 없는 값이면 경고 줄이 있다.</summary>
public sealed record KeepDataReading(bool KeepsData, string? WarningLine);

/// <summary>MSI 속성 KEEP_DATA의 해석(INS-003 BR-17).</summary>
public static class KeepDataValue
{
    // 지운 데이터는 되돌릴 수 없어 알 수 없는 값은 남김으로 읽는다.
    public static KeepDataReading Read(string value) => value switch
    {
        "" or "0" => new KeepDataReading(false, null),
        "1" => new KeepDataReading(true, null),
        _ => new KeepDataReading(true, $"경고: KEEP_DATA (값 '{value}'을(를) 알 수 없어 데이터를 남깁니다)"),
    };
}
