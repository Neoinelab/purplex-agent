using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>실패 원인을 나누고 응답 문구를 정해진 글자로 적는다(PORTAL-002 BR-14·BR-21, 4.3절).</summary>
public sealed class RuleFailureTextTests
{
    private const string Restored = "규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다";

    // Scenario: PORTAL-002/S-04 검증 오류 목록으로 원인을 나눈다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-04")]
    [InlineData(new[] { "offset 12: 예상하지 못한 문자입니다 (})" }, "JSON 문법 오류: offset 12: 예상하지 못한 문자입니다 (})")]
    [InlineData(new[] { "kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)" }, "문서 종류가 맞지 않습니다: kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)")]
    [InlineData(
        new[] { "apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2)", "kind: 알 수 없는 문서 종류입니다 (X)" },
        "문서 종류가 맞지 않습니다: apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2); kind: 알 수 없는 문서 종류입니다 (X)")]
    [InlineData(new[] { "문서: 최상위는 JSON 객체여야 합니다 (배열)" }, "Validation failed: 1 error")]
    public void ValidationFailed_ErrorList_SplitsCauseAndKeepsErrorsInOrder(string[] errors, string message)
    {
        var response = RuleResponses.ValidationFailed(errors);

        Assert.False(response.Success);
        Assert.Equal(message, response.Message);
        Assert.Equal(errors, response.ValidationErrors);
    }

    // Scenario: PORTAL-002/S-05 검증 실패 문구는 오류 수를 적고 오류는 받은 순서 그대로 싣는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-05")]
    public void ValidationFailed_TwoErrors_CountsAndListsInOrderAfterHeader()
    {
        string[] errors = ["rules[1].match.atributes: 알 수 없는 키입니다", "rules[3]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다"];

        var response = RuleResponses.ValidationFailed(errors);

        Assert.Equal("Validation failed: 2 errors", response.Message);
        using var payload = JsonDocument.Parse(response.Payload);
        Assert.Equal(["header", "validation_errors"], payload.RootElement.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(errors, payload.RootElement.GetProperty("validation_errors").EnumerateArray().Select(e => e.GetString()).ToArray());
    }

    // Scenario: PORTAL-002/S-06 되돌림 결과 글자는 남은 표시로 정해진다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-06")]
    [InlineData(false, false, "규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다")]
    [InlineData(true, false, "공유 메모리는 되돌렸지만 규칙 파일은 되돌리지 못했습니다")]
    [InlineData(false, true, "규칙 파일은 되돌렸지만 공유 메모리는 되돌리지 못했습니다")]
    [InlineData(true, true, "규칙 파일과 공유 메모리를 되돌리지 못했습니다")]
    public void DllRejected_NotesFromRollback_ChooseRestoreText(bool fileNotRestored, bool memoryNotRestored, string result)
    {
        var notes = new List<string>();
        if (fileNotRestored)
        {
            notes.Add(ApplyOutcome.FileNotRestored);
        }

        if (memoryNotRestored)
        {
            notes.Add(ApplyOutcome.MemoryNotRestored);
        }

        var response = RuleResponses.DllRejected("bad rule", notes);

        Assert.Equal($"LDAP DLL이 규칙을 거부했습니다: bad rule ({result})", response.Message);
    }

    public static TheoryData<string, bool, string> Texts => new()
    {
        { "연결 없음", true, "Configuration updated successfully (LDAP DLL이 연결되어 있지 않아 적용은 DLL이 연결된 뒤 확인합니다)" },
        { "LDAP 꺼짐", false, "LDAP 보호가 꺼져 있습니다 (ProtectionMode=Rpc)" },
        { "RPC 시작 안 됨", false, "RPC 보호가 시작되지 않았습니다 (시작 경로 오류)" },
        { "LDAP 차례 없음", false, "LDAP 규칙 처리 차례를 60초 안에 얻지 못해 배포하지 않았습니다" },
        { "저장 실패", false, "규칙 파일을 저장하지 못해 이전 규칙을 유지합니다: IOException" },
        { "응답 없음", false, "LDAP DLL의 적용 보고가 없습니다 (no_response, 같은 규칙을 4번 쓰고 40초 기다림) (" + Restored + ")" },
        { "해시 불일치", false, "LDAP DLL이 보고한 해시가 에이전트와 다릅니다 (DLL은 이 규칙을 적용했고 되돌리지 않았습니다)" },
        { "거부 제어문자", false, """LDAP DLL이 규칙을 거부했습니다: a\u000Ab (규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다)""" },
        { "처리 예외", false, "규칙 배포를 처리하다 오류가 났습니다 (InvalidOperationException)" },
    };

    // Scenario: PORTAL-002/S-07 응답 문구가 4.3절 글자와 같다
    [Theory]
    [MemberData(nameof(Texts))]
    [Trait("Scenario", "PORTAL-002/S-07")]
    public void Header_EachCase_HasSpecText(string name, bool success, string message)
    {
        var response = name switch
        {
            "연결 없음" => RuleResponses.DllNotConnected(),
            "LDAP 꺼짐" => RuleResponses.ProtectionOff(RuleDeployKind.Ldap, ProtectionMode.Rpc),
            "RPC 시작 안 됨" => RuleResponses.NotStarted(RuleDeployKind.Rpc, RuleStartFailure.PathError),
            "LDAP 차례 없음" => RuleResponses.QueueTimeout(RuleDeployKind.Ldap),
            "저장 실패" => RuleResponses.SaveFailed("IOException"),
            "응답 없음" => RuleResponses.DllNoResponse(4, 40, []),
            "해시 불일치" => RuleResponses.DllMismatch(),
            "거부 제어문자" => RuleResponses.DllRejected("a\nb", []),
            _ => RuleResponses.Unexpected("InvalidOperationException"),
        };

        Assert.Equal(success, response.Success);
        Assert.Equal(message, response.Message);
    }

    // Scenario: PORTAL-002/S-07 응답 문구가 4.3절 글자와 같다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-07")]
    [InlineData(RuleStartFailure.NotSystem, "실행 계정이 SYSTEM이 아닙니다")]
    [InlineData(RuleStartFailure.OffsetsUnavailable, "함수 위치를 구하지 못했습니다")]
    [InlineData(RuleStartFailure.PathError, "시작 경로 오류")]
    public void NotStarted_EachCause_NamesTheCause(RuleStartFailure cause, string text)
    {
        var response = RuleResponses.NotStarted(RuleDeployKind.Ldap, cause);

        Assert.Equal($"LDAP 보호가 시작되지 않았습니다 ({text})", response.Message);
    }
}
