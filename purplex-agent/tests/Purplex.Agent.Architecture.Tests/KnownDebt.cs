namespace Purplex.Agent.Architecture.Tests;

/// <summary>
/// 규칙별로 받아 둔 위반 키(HAR-001 BR-9·BR-10). 항목은 위반 키와 글자 그대로 같은 문자열 한 줄이며 바로 위 한 줄에 사유와 해소할 스펙 ID를 적는다.
/// Phase 0은 부채 0에서 시작했고 목록은 줄어들기만 한다(BR-11). 항목을 더하려면 스펙 변경과 사람 승인이 필요하다.
/// </summary>
internal static class KnownDebt
{
    public static IReadOnlyList<string> A1 { get; } = [];

    public static IReadOnlyList<string> A2 { get; } = [];

    public static IReadOnlyList<string> A3 { get; } = [];

    public static IReadOnlyList<string> A4 { get; } = [];

    public static IReadOnlyList<string> A5 { get; } = [];

    public static IReadOnlyList<string> A6 { get; } = [];

    public static IReadOnlyList<string> A7 { get; } = [];

    public static IReadOnlyList<string> A8 { get; } = [];

    public static IReadOnlyList<string> A9 { get; } = [];

    public static IReadOnlyList<string> A10 { get; } = [];

    public static IReadOnlyList<string> A11 { get; } = [];

    public static IReadOnlyList<string> A12 { get; } = [];
}
