namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>규칙 ID와 실패 메시지 머리에 쓰는 이름(HAR-001 3.3절 표).</summary>
internal sealed record DesignRule(string Id, string Name);

/// <summary>A1~A12 목록. 이름은 fault-injection이 찾는 메시지 머리(BR-7·BR-48)이므로 바꾸면 스펙 변경이다.</summary>
internal static class DesignRules
{
    public static IReadOnlyList<DesignRule> Catalog { get; } =
    [
        new("A1", "의존 방향"),
        new("A2", "Core I/O 금지"),
        new("A3", "서비스 로케이터 금지"),
        new("A4", "가변 static 금지"),
        new("A5", "P/Invoke 위치"),
        new("A6", "record 불변"),
        new("A7", "인터페이스 크기"),
        new("A8", "가변 콜백 금지"),
        new("A9", "인터페이스 default 구현 금지"),
        new("A10", "빈 본문 구현 금지"),
        new("A11", "협력자 묶음 주입 금지"),
        new("A12", "LDAP/RPC 쌍둥이 금지"),
    ];

    public static DesignRule Get(string id) =>
        Catalog.FirstOrDefault(r => r.Id == id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "알 수 없는 규칙 ID");
}
