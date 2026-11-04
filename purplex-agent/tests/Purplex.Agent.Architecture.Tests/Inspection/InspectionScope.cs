namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>
/// 규칙이 보는 타입 집합. 실제 검사는 제품 어셈블리 전체, 검사기 테스트는 표본 이름공간이다.
/// 범위 안 타입이 곧 소유 타입이라 A10·A11의 "사용자 인터페이스·협력자" 판정도 같은 집합을 쓴다.
/// </summary>
internal sealed class InspectionScope
{
    private readonly HashSet<Type> _owned;

    private InspectionScope(IReadOnlyList<Type> types)
    {
        Types = types;
        _owned = [.. types];
    }

    /// <summary>컴파일러·도구 생성 타입까지 포함한 전체 타입.</summary>
    public IReadOnlyList<Type> Types { get; }

    /// <summary>BR-8 제외를 적용한 사용자 타입.</summary>
    public IEnumerable<Type> OwnedTypes => Types.Where(GeneratedCode.IsUserType);

    public static InspectionScope Of(IEnumerable<Type> types) =>
        new(types.Distinct().OrderBy(t => t.FullName, StringComparer.Ordinal).ToList());

    /// <summary>생성된 제네릭 형식은 정의로 바꿔 소유 여부를 본다.</summary>
    public bool Owns(Type type) =>
        _owned.Contains(type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericTypeDefinition() : type);
}
