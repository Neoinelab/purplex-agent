using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Features;

/// <summary>Feature: 에이전트는 purplex-rules.dll을 P/Invoke로 불러 같은 검증 결과를 받는다. 대체 없음: 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class RulesWrapperFeature : IDisposable
{
    private NativeRuleDocumentValidator? _validator;

    // Scenario: AGT-001/S-04 한국어 오류 문자열이 P/Invoke 경계를 그대로 넘는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-04")]
    public void EmptyDocument_IsRejectedWithKoreanErrorIntact()
    {
        // Given
        GivenLibraryInApplicationFolder();
        var document = GivenZeroLengthDocument();
        // When
        var result = WhenValidated(document);
        // Then
        ThenRejectedWithErrors(result, "offset 0: 문서가 비어 있습니다");
    }

    // Scenario: AGT-001/S-09 C#이 P/Invoke로 ABI 버전을 얻는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-09")]
    public void NativeLibraryInBuildOutput_ReportsAbiVersionOne()
    {
        // Given
        GivenLibraryInApplicationFolder();
        // When
        var version = WhenAbiVersionRead();
        // Then
        ThenVersionIsOneAndAbiCheckPasses(version);
    }

    // Scenario: AGT-001/S-37 래퍼는 DLL이 돌려준 실패 상태를 문서 거부로 바꾸지 않는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-37")]
    public void OutOfRangeExpectedKind_FailsWithStatusInsteadOfReportingRejection()
    {
        // Given
        GivenLibraryInApplicationFolder();
        var document = GivenEmptyLdapRuleSetSample();
        // When
        var failure = WhenValidatedExpectingFailure(document, (RuleKind)4);
        // Then
        ThenFailedWithMessage(failure, "규칙 해석 DLL 호출에 실패했습니다 (상태 -1)");
    }

    public void Dispose() => _validator?.Dispose();

    private static byte[] GivenZeroLengthDocument() => Array.Empty<byte>();

    private static byte[] GivenEmptyLdapRuleSetSample() => File.ReadAllBytes(ContractSamples.PathOf("rules/ldap-empty.json"));

    private void GivenLibraryInApplicationFolder() => _validator = new NativeRuleDocumentValidator(AppContext.BaseDirectory);

    private RuleValidationResult WhenValidated(byte[] document) => _validator!.Validate(document, RuleKind.Any);

    private uint WhenAbiVersionRead() => _validator!.ReadAbiVersion();

    private RulesLibraryException WhenValidatedExpectingFailure(byte[] document, RuleKind kind) =>
        Assert.Throws<RulesLibraryException>(() => _validator!.Validate(document, kind));

    private static void ThenFailedWithMessage(RulesLibraryException failure, string expectedMessage) =>
        Assert.Equal(expectedMessage, failure.Message);

    private static void ThenRejectedWithErrors(RuleValidationResult result, string expectedError)
    {
        Assert.False(result.Accepted);
        Assert.Equal(new[] { expectedError }, result.Errors);
    }

    private static void ThenVersionIsOneAndAbiCheckPasses(uint version)
    {
        Assert.Equal(1u, version);
        Assert.Null(Record.Exception(() => RulesAbi.Verify(version)));
    }
}
