namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>키에 쓰는 형식 이름(HAR-001 2절 "형식 이름").</summary>
internal static class TypeNames
{
    /// <summary>.NET 전체 이름. 생성된 제네릭은 정의 이름(<c>Name`1</c>)으로 써서 키에 형식 인수가 섞이지 않게 한다.</summary>
    public static string Of(Type type)
    {
        var plain = type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericTypeDefinition() : type;
        return plain.FullName ?? plain.Name;
    }
}
