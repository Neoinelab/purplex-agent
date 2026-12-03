using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>
/// 정리 대상 이름 판단(LOG-001 BR-5~BR-8). 계약(Core.LogRetention): <c>RetentionNameMatcher.ForMainLog(logPath)</c>·<c>ForSentEvents()</c>,
/// <c>Match(fileName)</c>은 대상이 아니면 null, 대상이면 <c>RetentionFileName(Date, IsCompressed)</c>. 정적 <c>CompressedNameOf(name)</c>.
/// </summary>
public sealed class RetentionFileNameTests
{
    private static string Describe(RetentionFileName? match) =>
        match is null ? "대상 아님" : $"대상 {match.Date:yyyy-MM-dd} {(match.IsCompressed ? "압축" : "압축 아님")}";

    // Scenario: LOG-001/S-04 주 로그 폴더의 이름을 정리 대상인지 가린다
    [Theory]
    [Trait("Scenario", "LOG-001/S-04")]
    [InlineData("agent-.log", "agent-20261102.log", "대상 2026-11-02 압축 아님")]
    [InlineData("agent-.log", "AGENT-20261102.LOG", "대상 2026-11-02 압축 아님")]
    [InlineData("agent-.log", "agent-20261102_001.log", "대상 2026-11-02 압축 아님")]
    [InlineData("agent-.log", "agent-20261102_1234.log", "대상 2026-11-02 압축 아님")]
    [InlineData("agent-.log", "agent-20261102.log.gz", "대상 2026-11-02 압축")]
    [InlineData("agent-.log", "agent-20261102_001.log.gz", "대상 2026-11-02 압축")]
    [InlineData("agent-.log", "agent-.log", "대상 아님")]
    [InlineData("agent-.log", "agent-1.log", "대상 아님")]
    [InlineData("agent-.log", "agent-notes.log", "대상 아님")]
    [InlineData("agent-.log", "agent-20261302.log", "대상 아님")]
    [InlineData("agent-.log", "agent-20260230.log", "대상 아님")]
    [InlineData("agent-.log", "agent-2026110.log", "대상 아님")]
    [InlineData("agent-.log", "agent-20261102_01.log", "대상 아님")]
    [InlineData("agent-.log", "agent-20261102.log.zip", "대상 아님")]
    [InlineData("agent-.log", "agent-20261102.log.gz.tmp", "대상 아님")]
    [InlineData("agent-.log", "appsettings.json", "대상 아님")]
    [InlineData("purplex-.txt", "purplex-20261102.txt.gz", "대상 2026-11-02 압축")]
    [InlineData("purplex-.txt", "agent-20261102.log", "대상 아님")]
    public void Match_MainLogName_FollowsTemplateAndDateRules(string template, string name, string expected)
    {
        var matcher = RetentionNameMatcher.ForMainLog(Path.Combine(@"C:\ProgramData\PurpleXAgent\logs", template));

        Assert.Equal(expected, Describe(matcher.Match(name)));
    }

    // Scenario: LOG-001/S-05 보낸 이벤트 기록 폴더의 이름을 정리 대상인지 가린다
    [Theory]
    [Trait("Scenario", "LOG-001/S-05")]
    [InlineData("ldap-sent-20261102.log", "대상 2026-11-02 압축 아님")]
    [InlineData("rpc-sent-20261102.log", "대상 2026-11-02 압축 아님")]
    [InlineData("RPC-SENT-20261102.LOG.GZ", "대상 2026-11-02 압축")]
    [InlineData("ldap-sent-.log", "대상 아님")]
    [InlineData("smb-sent-20261102.log", "대상 아님")]
    [InlineData("ldap-sent-20261102_001.log", "대상 아님")]
    [InlineData("ldap-sent-20261131.log", "대상 아님")]
    public void Match_SentEventName_FollowsFixedNames(string name, string expected)
    {
        Assert.Equal(expected, Describe(RetentionNameMatcher.ForSentEvents().Match(name)));
    }

    // Scenario: LOG-001/S-07 압축 파일 이름은 원래 이름 뒤에 .gz를 붙이고 포털 로그 기능이 압축 파일로 알아본다
    [Theory]
    [Trait("Scenario", "LOG-001/S-07")]
    [InlineData("agent-20261102.log", "agent-20261102.log.gz")]
    [InlineData("agent-20261102_001.log", "agent-20261102_001.log.gz")]
    public void CompressedNameOf_TargetName_AppendsGzAndPortalSeesCompressed(string name, string gz)
    {
        var compressedName = RetentionNameMatcher.CompressedNameOf(name);

        Assert.Equal(gz, compressedName);
        Assert.Equal(LogFileKind.Compressed, LogFileNamePattern.From("agent-.log").Classify(compressedName));
    }
}
