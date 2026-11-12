using System.Reflection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// RPC 수신 구성 요소의 생성 방법 계약(RPC-004 BR-26): <c>RpcEventIntake</c>는 일반 로그(<c>IAgentLog</c>)를 받는 생성 방법이 없고,
/// 모든 공개 생성 방법이 <c>RpcLogGate</c>(로그 빈도 제한)를 받는다.
/// </summary>
public sealed class RpcIntakeConstructorTests
{
    private static ConstructorInfo[] Visible() => typeof(RpcEventIntake)
        .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        .Where(constructor => !constructor.IsPrivate)
        .ToArray();

    // Scenario: RPC-004/S-28 RPC 수신 구성 요소에는 빈도 제한 없이 로그를 쓰는 생성 방법이 없다
    [Fact]
    [Trait("Scenario", "RPC-004/S-28")]
    public void Constructors_NoneAcceptPlainAgentLog()
    {
        // Given
        var constructors = Visible();
        // When
        var parameterTypes = constructors.SelectMany(constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType));
        // Then
        Assert.NotEmpty(constructors);
        Assert.DoesNotContain(typeof(IAgentLog), parameterTypes);
    }

    // Scenario: RPC-004/S-28 RPC 수신 구성 요소에는 빈도 제한 없이 로그를 쓰는 생성 방법이 없다
    [Fact]
    [Trait("Scenario", "RPC-004/S-28")]
    public void Constructors_EveryOneAcceptsRateLimitGate()
    {
        // Given
        var constructors = Visible();
        // When
        var gateless = constructors.Where(constructor => constructor.GetParameters().All(parameter => parameter.ParameterType != typeof(RpcLogGate)));
        // Then
        Assert.NotEmpty(constructors);
        Assert.Empty(gateless);
    }
}
