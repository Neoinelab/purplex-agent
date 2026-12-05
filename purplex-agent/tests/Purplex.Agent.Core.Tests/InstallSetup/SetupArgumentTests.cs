using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// setup 인수 해석과 속성 검증(INS-002 BR-6·BR-7·BR-13~BR-16). 기대하는 계약:
/// <c>SetupPlanner.Plan(arguments, paths)</c>가 <c>SetupPlan</c>(ExitCode, ErrorLines, Steps, Options, CertificateFolderToCreate)을 돌려준다.
/// </summary>
public sealed class SetupArgumentTests
{
    private const string UrlAllowed = "http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL";
    private const string TokenAllowed = "공백·제어 문자가 없는 글자";

    private static readonly Dictionary<string, string> EmptyRegistry = new(StringComparer.Ordinal);

    private static SetupPlan Plan(IReadOnlyList<string> arguments) => SetupPlanner.Plan(arguments, SetupSamples.FakePaths, EmptyRegistry);

    // Scenario: INS-002/S-01 올바른 값 9개는 오류 없이 받아들인다
    [Fact]
    [Trait("Scenario", "INS-002/S-01")]
    public void Plan_NineValidValues_HasNoErrorsAndPlansStepsTwoToNine()
    {
        // Given
        var arguments = SetupSamples.With(
            "SERVER_PORTAL_URL=https://portal.example:8443", "PROTECTION_MODE=Rpc", "AGENT_ID=dc01", "USE_TLS=1",
            "GRPC_TLS=false", @"TLS_CERT_DIR=D:\certs", "RUN_OFFSET_EXTRACTION=1", "PORTAL_TOKEN=" + SetupSamples.Token);
        // When
        var plan = Plan(arguments);
        // Then
        Assert.Empty(plan.ErrorLines);
        Assert.Equal(0, plan.ExitCode);
        Assert.Equal(
            ["설정 덮어쓰기 파일", "포털 토큰", "빈 규칙 파일", "인증서 폴더", "서비스 환경 값", "설치 입력값 저장", "심볼 캐시 폴더", "함수 주소 계산"],
            plan.Steps);
    }

    // Scenario: INS-002/S-02 허용 밖 값은 속성 이름과 허용 문구로 거부한다
    [Theory]
    [Trait("Scenario", "INS-002/S-02")]
    [InlineData("SERVER_PORTAL_URL", "ftp://portal", UrlAllowed)]
    [InlineData("SERVER_PORTAL_URL", "https://u:p@portal", UrlAllowed)]
    [InlineData("PROTECTION_MODE", "ldpa", "Ldap, Rpc, Both")]
    [InlineData("AGENT_PROFILE", "Test", "Local, Dev, Production")]
    [InlineData("AGENT_ID", "   ", "auto 또는 비어 있지 않은 이름")]
    [InlineData("USE_TLS", "yes", "1, 0, true, false")]
    [InlineData("GRPC_TLS", "2", "1, 0, true, false")]
    [InlineData("TLS_CERT_DIR", "certs", "절대 경로")]
    [InlineData("TLS_CERT_DIR", @"\certs", "절대 경로")]
    [InlineData("RUN_OFFSET_EXTRACTION", "true", "0, 1")]
    public void Plan_ValueOutsideAllowed_ReportsNameAndAllowedText(string name, string value, string allowed)
    {
        // Given
        var arguments = SetupSamples.With($"{name}={value}");
        // When
        var plan = Plan(arguments);
        // Then
        Assert.Equal([$"설정 오류: {name} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})"], plan.ErrorLines);
        Assert.Equal(1, plan.ExitCode);
    }

    // Scenario: INS-003/S-05 빈 AGENT_PROFILE 속성은 더는 거부하지 않는다
    [Theory]
    [Trait("Scenario", "INS-003/S-05")]
    [InlineData("AGENT_PROFILE", "Production")]
    public void Plan_EmptyProfileWithEmptyRegistry_IsAcceptedAsProduction(string name, string expected)
    {
        // Given
        var arguments = SetupSamples.NoProfile();
        // When
        var plan = Plan(arguments);
        // Then
        Assert.Empty(plan.ErrorLines);
        Assert.Equal(0, plan.ExitCode);
        Assert.Equal(expected, plan.Inputs[name].Value);
        Assert.Equal(expected, plan.Options!.AgentProfile);
        Assert.Contains("완료: 이전 입력값 (가져온 값 0개)", plan.PreviousInputLines);
    }

    // Scenario: INS-002/S-03 틀린 값이 여럿이면 모두 BR-1 순서로 알리고 쓰기 단계를 계획하지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-03")]
    public void Plan_SeveralInvalidValues_ReportsAllInNameOrderAndPlansNoSteps()
    {
        // Given
        var arguments = SetupSamples.With("GRPC_TLS=maybe", "PROTECTION_MODE=all");
        // When
        var plan = Plan(arguments);
        // Then
        Assert.Equal(2, plan.ErrorLines.Count);
        Assert.StartsWith("설정 오류: PROTECTION_MODE ", plan.ErrorLines[0], StringComparison.Ordinal);
        Assert.StartsWith("설정 오류: GRPC_TLS ", plan.ErrorLines[1], StringComparison.Ordinal);
        Assert.Empty(plan.Steps);
        Assert.Equal(1, plan.ExitCode);
    }

    // Scenario: INS-002/S-04 틀린 토큰은 값을 숨긴 채 거부한다
    [Theory]
    [Trait("Scenario", "INS-002/S-04")]
    [InlineData("tok INS002")]
    [InlineData("tok\tINS002")]
    [InlineData("   ")]
    public void Plan_InvalidToken_RejectsWithHiddenValue(string token)
    {
        // Given
        var arguments = SetupSamples.With("PORTAL_TOKEN=" + token);
        // When
        var plan = Plan(arguments);
        // Then
        var expected = $"설정 오류: PORTAL_TOKEN 값 '(숨김)'이(가) 올바르지 않습니다 (허용: {TokenAllowed})";
        Assert.Equal([expected], plan.ErrorLines);
        Assert.DoesNotContain("tok", plan.ErrorLines[0], StringComparison.Ordinal);
        Assert.DoesNotContain("INS002", plan.ErrorLines[0], StringComparison.Ordinal);
    }

    // Scenario: INS-002/S-05 대소문자를 가리지 않는 값과 빈 값을 받아들인다
    [Theory]
    [Trait("Scenario", "INS-002/S-05")]
    [InlineData("PROTECTION_MODE", "ldap", "Ldap")]
    [InlineData("PROTECTION_MODE", "", "주지 않음")]
    [InlineData("AGENT_PROFILE", "production", "Production")]
    [InlineData("USE_TLS", "TRUE", "참")]
    [InlineData("GRPC_TLS", "0", "거짓")]
    [InlineData("AGENT_ID", "auto", "auto")]
    [InlineData("TLS_CERT_DIR", "", @"<데이터>\certs")]
    [InlineData("RUN_OFFSET_EXTRACTION", "", "끔")]
    [InlineData("PORTAL_TOKEN", " tok-INS002-abc ", "tok-INS002-abc")]
    public void Plan_CaseInsensitiveAndEmptyValues_AreAcceptedWithNormalizedResult(string name, string value, string expected)
    {
        // Given
        var arguments = SetupSamples.With($"{name}={value}");
        // When
        var plan = Plan(arguments);
        // Then
        Assert.Empty(plan.ErrorLines);
        var options = plan.Options!;
        var actual = name switch
        {
            "PROTECTION_MODE" => options.ProtectionMode ?? "주지 않음",
            "AGENT_PROFILE" => options.AgentProfile,
            "USE_TLS" => options.UseTls == true ? "참" : "거짓",
            "GRPC_TLS" => options.GrpcTls == true ? "참" : "거짓",
            "AGENT_ID" => options.AgentId,
            "TLS_CERT_DIR" => options.CertificateDirectory,
            "RUN_OFFSET_EXTRACTION" => options.RunOffsetExtraction ? "켬" : "끔",
            _ => options.PortalToken,
        };
        Assert.Equal(expected.Replace("<데이터>", SetupSamples.FakePaths.ProgramDataDirectory, StringComparison.Ordinal), actual);
    }

    // Scenario: INS-002/S-06 인수 형식이 틀리면 사용 오류 한 줄과 종료 코드 2다
    [Theory]
    [Trait("Scenario", "INS-002/S-06")]
    [InlineData("AGENT_ID 빼기", "setup 인수가 없습니다: AGENT_ID")]
    [InlineData("AGENT_ID=dc02 더하기", "사용 오류: 10번째 인수의 형식이 올바르지 않습니다")]
    [InlineData("COLLECTOR_URL=x 더하기", "사용 오류: 10번째 인수의 형식이 올바르지 않습니다")]
    [InlineData("VERBOSE 더하기", "사용 오류: 10번째 인수의 형식이 올바르지 않습니다")]
    [InlineData("소문자 이름", "사용 오류: 2번째 인수의 형식이 올바르지 않습니다")]
    [InlineData("토큰 두 번", "사용 오류: 10번째 인수의 형식이 올바르지 않습니다")]
    [InlineData("인수 없음", "setup 인수가 없습니다: SERVER_PORTAL_URL")]
    public void Plan_MalformedArguments_ReportsOneUsageLineWithExitCodeTwo(string caseName, string message)
    {
        // Given
        var arguments = ArgumentsOf(caseName);
        // When
        var plan = Plan(arguments);
        // Then
        Assert.Equal([message], plan.ErrorLines);
        Assert.Equal(2, plan.ExitCode);
        Assert.Empty(plan.Steps);
    }

    // Scenario: INS-002/S-06 인수 형식이 틀리면 사용 오류 한 줄과 종료 코드 2다
    [Theory]
    [Trait("Scenario", "INS-002/S-06")]
    [InlineData("따옴표가 뒤 인수를 삼킨 인수", 7)]
    [InlineData("알 수 없는 이름 뒤에 토큰이 붙은 인수", 10)]
    [InlineData("등호 없는 인수 뒤에 토큰이 붙은 인수", 10)]
    public void Plan_TokenMergedIntoMalformedArgument_NeverShowsArgumentValue(string caseName, int position)
    {
        // Given
        var arguments = MergedArgumentsOf(caseName);
        // When
        var plan = Plan(arguments);
        // Then
        Assert.Equal([$"사용 오류: {position}번째 인수의 형식이 올바르지 않습니다"], plan.ErrorLines);
        Assert.DoesNotContain(SetupSamples.Token, string.Join('\n', plan.ErrorLines), StringComparison.Ordinal);
        Assert.Equal(2, plan.ExitCode);
        Assert.Empty(plan.Steps);
    }

    private static List<string> MergedArgumentsOf(string caseName)
    {
        var token = "PORTAL_TOKEN=" + SetupSamples.Token;
        var arguments = SetupSamples.Defaults();
        switch (caseName)
        {
            case "따옴표가 뒤 인수를 삼킨 인수":
                // Windows가 뒤 인수 둘을 한 인수로 붙인 모양이다.
                arguments = [.. arguments.Take(6), "TLS_CERT_DIR=D:\\certs\" RUN_OFFSET_EXTRACTION=0 " + token];
                break;
            case "알 수 없는 이름 뒤에 토큰이 붙은 인수":
                arguments.Add("COLLECTOR_URL=x " + token);
                break;
            default:
                arguments.Add("VERBOSE " + token);
                break;
        }

        return arguments;
    }

    private static List<string> ArgumentsOf(string caseName)
    {
        var arguments = SetupSamples.Defaults();
        switch (caseName)
        {
            case "AGENT_ID 빼기":
                arguments.Remove("AGENT_ID=");
                break;
            case "소문자 이름":
                arguments[arguments.IndexOf("PROTECTION_MODE=")] = "protection_mode=";
                break;
            case "인수 없음":
                arguments.Clear();
                break;
            default:
                arguments.Add(caseName.Replace(" 더하기", string.Empty, StringComparison.Ordinal));
                if (caseName == "토큰 두 번")
                {
                    arguments[^1] = "PORTAL_TOKEN=" + SetupSamples.Token;
                }

                break;
        }

        return arguments;
    }
}
