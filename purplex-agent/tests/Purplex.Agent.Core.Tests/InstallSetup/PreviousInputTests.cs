using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// 속성, 레지스트리, 기본값을 합치는 순수 로직(INS-003 BR-38~BR-43). 기대하는 계약:
/// <c>SetupPlanner.Plan(arguments, paths, stored)</c>의 <c>stored</c>는 레지스트리에서 읽은 이름=값 표이고,
/// <c>SetupPlan</c>은 <c>Inputs</c>(7개 이름별 합친 값과 출처), <c>PreviousInputLines</c>, <c>InputStorage</c>(저장 계획)를 가진다.
/// </summary>
public sealed class PreviousInputTests
{
    private const string NotGiven = "주지 않음";

    private static readonly string[] StoredNames =
        ["SERVER_PORTAL_URL", "PROTECTION_MODE", "AGENT_PROFILE", "AGENT_ID", "USE_TLS", "GRPC_TLS", "TLS_CERT_DIR"];

    private static SetupPlan Plan(IReadOnlyList<string> arguments, params (string Name, string Value)[] stored) =>
        SetupPlanner.Plan(arguments, SetupSamples.FakePaths, stored.ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal));

    // Scenario: INS-003/S-01 값은 속성, 레지스트리, 기본값 순서로 정해진다
    [Theory]
    [Trait("Scenario", "INS-003/S-01")]
    [InlineData("SERVER_PORTAL_URL", "https://p2.example", "https://p1.example", "https://p2.example", SetupInputSource.Property)]
    [InlineData("SERVER_PORTAL_URL", "", "https://p1.example", "https://p1.example", SetupInputSource.Registry)]
    [InlineData("SERVER_PORTAL_URL", "", null, NotGiven, SetupInputSource.Default)]
    [InlineData("PROTECTION_MODE", "", "Ldap", "Ldap", SetupInputSource.Registry)]
    [InlineData("AGENT_PROFILE", "", "Dev", "Dev", SetupInputSource.Registry)]
    [InlineData("AGENT_PROFILE", "", null, "Production", SetupInputSource.Default)]
    [InlineData("AGENT_PROFILE", "Local", "Dev", "Local", SetupInputSource.Property)]
    [InlineData("TLS_CERT_DIR", "", @"D:\certs", @"D:\certs", SetupInputSource.Registry)]
    public void Plan_PropertyRegistryDefault_ChoosesInThatOrder(string name, string property, string? registry, string merged, SetupInputSource source)
    {
        // Given
        (string, string)[] stored = registry is null ? [] : [(name, registry)];
        // When
        var plan = Plan(SetupSamples.NoProfile($"{name}={property}"), stored);
        // Then
        Assert.Equal(merged, plan.Inputs[name].Value ?? NotGiven);
        Assert.Equal(source, plan.Inputs[name].Source);
    }

    // Scenario: INS-003/S-02 함수 주소 계산 여부와 토큰은 레지스트리에서 읽지도 저장하지도 않는다
    [Fact]
    [Trait("Scenario", "INS-003/S-02")]
    public void Plan_OffsetFlagAndToken_AreNeitherReadFromNorSavedToRegistry()
    {
        // Given
        var arguments = SetupSamples.NoProfile("PORTAL_TOKEN=" + SetupSamples.UpgradeToken);
        // When
        var plan = Plan(arguments, ("RUN_OFFSET_EXTRACTION", "1"), ("PORTAL_TOKEN", SetupSamples.UpgradeToken));
        // Then
        Assert.False(plan.Options!.RunOffsetExtraction);
        Assert.DoesNotContain("함수 주소 계산", plan.Steps);
        Assert.Equal(StoredNames.Order(StringComparer.Ordinal), plan.InputStorage.Select(change => change.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(plan.InputStorage, change => change.Value?.Contains(SetupSamples.UpgradeToken, StringComparison.Ordinal) ?? false);
        Assert.Contains("완료: 이전 입력값 (가져온 값 0개)", plan.PreviousInputLines);
        Assert.DoesNotContain(plan.PreviousInputLines.Concat(plan.ErrorLines), line => line.Contains(SetupSamples.UpgradeToken, StringComparison.Ordinal));
    }

    // Scenario: INS-003/S-03 허용 밖의 레지스트리 값은 쓰지 않고 경고한 뒤 기본값으로 간다
    [Fact]
    [Trait("Scenario", "INS-003/S-03")]
    public void Plan_InvalidRegistryValue_WarnsAndFallsBackToDefault()
    {
        // Given
        (string, string)[] stored = [("PROTECTION_MODE", "ldpa"), ("SERVER_PORTAL_URL", "https://p1.example")];
        // When
        var plan = Plan(SetupSamples.NoProfile(), stored);
        // Then
        Assert.Contains("경고: 이전 입력값 (PROTECTION_MODE 값이 올바르지 않아 쓰지 않습니다)", plan.PreviousInputLines);
        Assert.Null(plan.Inputs["PROTECTION_MODE"].Value);
        Assert.Equal(SetupInputSource.Default, plan.Inputs["PROTECTION_MODE"].Source);
        Assert.Contains("완료: 이전 입력값 (가져온 값 1개: SERVER_PORTAL_URL)", plan.PreviousInputLines);
        Assert.Empty(plan.ErrorLines);
        Assert.Equal(0, plan.ExitCode);
    }
}
