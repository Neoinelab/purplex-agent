using System.CodeDom.Compiler;
using System.Reflection;
using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class GeneratedCodeExclusionTests
{
    // 정규식 생성기의 타입은 표본 이름공간 밖에 생기므로 그 이름공간도 범위에 넣는다.
    private static readonly InspectionScope Scope = SampleScopes.Namespaces(
        "Purplex.Agent.Architecture.Tests.Samples.Generated",
        "System.Text.RegularExpressions.Generated");

    // Scenario: HAR-001/S-09 컴파일러·도구 생성 코드는 규칙 대상이 아니다
    [Fact]
    [Trait("Scenario", "HAR-001/S-09")]
    public void Scope_GeneratedSamples_ContainsCompilerAndToolGeneratedTypes()
    {
        var types = Scope.Types;

        Assert.Contains(types, t => t.Name.Contains('<', StringComparison.Ordinal));
        Assert.Contains(types, t => t.IsDefined(typeof(GeneratedCodeAttribute), false));
        Assert.Contains(types, t => t.Namespace == "System.Text.RegularExpressions.Generated");
        Assert.Contains(types, t => t.Name.Contains('<', StringComparison.Ordinal) && t.GetFields(AnyStatic).Any(f => !f.IsInitOnly));
        Assert.Contains(types, t => t.Name.Contains('<', StringComparison.Ordinal) && t.GetFields(AnyInstance).Any(IsOpenDelegateField));
    }

    private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    // 제외 규칙이 없으면 A4·A8에 걸릴 멤버가 범위 안에 실제로 있어야 이 시나리오가 의미를 가진다.
    private static bool IsOpenDelegateField(FieldInfo field) =>
        !field.IsInitOnly && !field.IsPrivate && typeof(Delegate).IsAssignableFrom(field.FieldType);

    // Scenario: HAR-001/S-09 컴파일러·도구 생성 코드는 규칙 대상이 아니다
    [Fact]
    [Trait("Scenario", "HAR-001/S-09")]
    public void CheckStaticAndCallbacks_GeneratedCode_ReportsNothing()
    {
        var statics = MutableStaticRule.Check(Scope);
        var callbacks = CallbackMutabilityRule.Check(Scope);

        Assert.Empty(statics);
        Assert.Empty(callbacks);
    }
}
