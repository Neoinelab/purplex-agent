namespace Purplex.Agent.Core.Offsets;

/// <summary>함수 위치를 얻지 못한 원인 글자. 서비스 로그와 offsets 명령 출력이 같은 글자를 쓰게 한 곳에 둔다.</summary>
public static class OffsetsFailureTexts
{
    public const string ChangedDuringLookup = "심볼을 찾는 동안 파일이 바뀌었습니다";

    public static string ReadFailed(string filePath, string error) => $"ntdsai.dll을 읽지 못했습니다 ({filePath}): {error}";

    public static string NotFound(IReadOnlyList<string> missingKeys) => "함수 위치를 찾지 못했습니다: " + string.Join(", ", missingKeys);
}
