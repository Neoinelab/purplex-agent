using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Hook;

public sealed class HookDocumentFactoryTests
{
    private static readonly DateTimeOffset FileTime = new(2026, 11, 4, 0, 0, 0, TimeSpan.Zero);

    private sealed class CountingSink : IHookDocumentSink
    {
        public List<(HookDocument Document, ApplyOrigin Origin)> Published { get; } = [];

        public Purplex.Agent.Core.SharedMemory.SharedRuleWriteResult Publish(HookDocument document, ApplyOrigin origin)
        {
            Published.Add((document, origin));
            return new Purplex.Agent.Core.SharedMemory.SharedRuleWriteResult(true, (ulong)Published.Count, null);
        }
    }

    private static (RuleApplier Applier, ScriptedRules Rules, CountingSink Sink) Build(bool offsetsAvailable = true)
    {
        var rules = new ScriptedRules { OffsetsAvailable = offsetsAvailable };
        var pipeline = new RuleNormalizationPipeline(rules, rules, rules);
        var options = new HookDocumentOptions { Offsets = rules, ProgramDataDirectory = @"C:\ProgramData\PurpleXAgent" };
        var factory = new HookDocumentFactory(pipeline, rules, options);
        var sink = new CountingSink();
        return (new RuleApplier(factory, sink), rules, sink);
    }

    // Scenario: LDAP-001/S-17 에이전트는 규칙 파일 바이트를 후킹 설정 문서로 바꿔 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-17")]
    public void Apply_ValidRules_WritesOneDocumentWhoseLogPathEndsWithHookLog()
    {
        var (applier, rules, sink) = Build();

        var result = applier.Apply(new RuleFileContent(ScriptedRules.Bytes("GOOD"), FileTime), ApplyOrigin.OperatorEdit);

        Assert.True(result.Applied);
        Assert.Single(sink.Published);
        Assert.EndsWith("ldap-hook.log", rules.LastLogPath, StringComparison.Ordinal);
        Assert.Equal(ApplyOrigin.OperatorEdit, sink.Published[0].Origin);
    }

    // Scenario: LDAP-001/S-17 에이전트는 규칙 파일 바이트를 후킹 설정 문서로 바꿔 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-17")]
    public void Apply_ValidRules_PassesResolvedSidsAndFileTimeToNormalization()
    {
        var (applier, rules, _) = Build();

        applier.Apply(new RuleFileContent(ScriptedRules.Bytes("GOOD"), FileTime), ApplyOrigin.Startup);

        Assert.Equal(FileTime, rules.LastContext!.DefaultUpdatedAt);
        Assert.Equal("S-1-5-21-1-2-3-500", rules.LastContext.SidTable["CORP\\Group"]);
    }

    // Scenario: LDAP-001/S-17 에이전트는 규칙 파일 바이트를 후킹 설정 문서로 바꿔 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-17")]
    public void Apply_RulesFailingValidation_ReturnsRuleErrorsAndWritesNothing()
    {
        var (applier, _, sink) = Build();

        var result = applier.Apply(new RuleFileContent(ScriptedRules.Bytes("INVALID"), FileTime), ApplyOrigin.OperatorEdit);

        Assert.False(result.Applied);
        Assert.Equal(["rules[0]: 오류 하나", "rules[1]: 오류 둘"], result.Errors);
        Assert.Empty(sink.Published);
    }

    // Scenario: LDAP-001/S-17 에이전트는 규칙 파일 바이트를 후킹 설정 문서로 바꿔 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-17")]
    public void Apply_OffsetsPortFails_ReturnsOffsetsErrorAndWritesNothing()
    {
        var (applier, _, sink) = Build(offsetsAvailable: false);

        var result = applier.Apply(new RuleFileContent(ScriptedRules.Bytes("GOOD"), FileTime), ApplyOrigin.OperatorEdit);

        Assert.False(result.Applied);
        Assert.Equal(["함수 위치를 구하지 못했습니다"], result.Errors);
        Assert.Empty(sink.Published);
    }
}
