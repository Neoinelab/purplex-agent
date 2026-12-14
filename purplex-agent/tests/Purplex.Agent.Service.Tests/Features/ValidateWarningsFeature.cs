using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: validate 명령은 경고 줄을 더하고 종료 코드는 그대로다. 대체: 콘솔(문자열). 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class ValidateWarningsFeature : IDisposable
{
    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    // Scenario: RULE-001/S-47 validate 명령은 경고 줄을 더하고 종료 코드는 그대로다
    [Fact]
    [Trait("Scenario", "RULE-001/S-47")]
    public async Task AppendixExample_IsAcceptedWithoutExtraLines()
    {
        // Given
        var path = _harness.Workspace.Write("rules.json", ContractSamples.ReadText("rules/appendix-b/b1-1.json"));
        // When
        var exitCode = await _harness.RunAsync("validate", path);
        // Then
        Assert.Equal(0, exitCode);
        Assert.Equal(new[] { $"통과: {path}" }, _harness.Captured.OutputLines);
    }

    // Scenario: RULE-001/S-47 validate 명령은 경고 줄을 더하고 종료 코드는 그대로다
    [Fact]
    [Trait("Scenario", "RULE-001/S-47")]
    public async Task DenyRule_IsAcceptedWithWarningLine()
    {
        // Given
        var path = _harness.Workspace.Write("rules.json", """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"action":"deny","match":{"operations":["delete"]}}]}""");
        // When
        var exitCode = await _harness.RunAsync("validate", path);
        // Then
        Assert.Equal(0, exitCode);
        Assert.Equal(
            new[] { $"통과: {path}", "  경고: rules[0].action: deny를 block으로 바꿔 적용합니다" },
            _harness.Captured.OutputLines);
    }

    // Scenario: RULE-001/S-47 validate 명령은 경고 줄을 더하고 종료 코드는 그대로다
    [Fact]
    [Trait("Scenario", "RULE-001/S-47")]
    public async Task RejectedExample_ListsErrorsAndExitsWithOne()
    {
        // Given
        var path = _harness.Workspace.Write("rules.json", ContractSamples.ReadText("rules/appendix-b/b4-3.json"));
        // When
        var exitCode = await _harness.RunAsync("validate", path);
        // Then
        Assert.Equal(1, exitCode);
        Assert.Equal(
            new[] { $"거부: {path}", "  - rules[0].match.atributes: 알 수 없는 키입니다" },
            _harness.Captured.OutputLines);
    }

    // Scenario: RULE-001/S-47 validate 명령은 경고 줄을 더하고 종료 코드는 그대로다
    [Fact]
    [Trait("Scenario", "RULE-001/S-47")]
    public async Task PlatformTargetExample_IsAccepted()
    {
        // Given
        var path = _harness.Workspace.Write("rules.json", ContractSamples.ReadText("rules/appendix-b/b3.json"));
        // When
        var exitCode = await _harness.RunWithServicesAsync(services => PermissiveRules.Register(services, _harness.ApplicationDirectory), "validate", path);
        // Then
        Assert.Equal(0, exitCode);
        Assert.Equal(new[] { $"통과: {path}" }, _harness.Captured.OutputLines);
    }

    // Scenario: RULE-001/S-47 validate 명령은 경고 줄을 더하고 종료 코드는 그대로다
    [Fact]
    [Trait("Scenario", "RULE-001/S-47")]
    public async Task UnresolvedGroup_IsAcceptedBecauseValidateDoesNoSidLookup()
    {
        // Given
        var path = _harness.Workspace.Write("rules.json", """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"action":"block","match":{"groups":["CORP\\Ghost Group"]}}]}""");
        // When
        var exitCode = await _harness.RunAsync("validate", path);
        // Then
        Assert.Equal(0, exitCode);
        Assert.Equal(new[] { $"통과: {path}" }, _harness.Captured.OutputLines);
    }

    public void Dispose() => _harness.Dispose();
}
