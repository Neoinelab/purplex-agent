using System.Text;
using Purplex.Agent.Communication.Pipes;

namespace Purplex.Agent.Communication.Tests;

public sealed class PipeLineSplitterTests
{
    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static (List<string> Lines, long Failed) Feed(params byte[][] chunks)
    {
        var splitter = new PipeLineSplitter();
        var lines = new List<string>();
        foreach (var chunk in chunks)
        {
            lines.AddRange(splitter.Feed(chunk).Select(line => Encoding.UTF8.GetString(line)));
        }

        return (lines, splitter.FailedCount);
    }

    // Scenario: LDAP-001/S-24 바이트 조각을 이어 줄로 나눈다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-24")]
    public void Feed_OneCompleteLine_ReturnsIt()
    {
        var (lines, failed) = Feed(Utf8("a\n"));

        Assert.Equal(["a"], lines);
        Assert.Equal(0, failed);
    }

    // Scenario: LDAP-001/S-24 바이트 조각을 이어 줄로 나눈다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-24")]
    public void Feed_LineSplitAcrossChunks_JoinsBytesBeforeSplitting()
    {
        var (lines, failed) = Feed(Utf8("ab"), Utf8("c\nd\n"));

        Assert.Equal(["abc", "d"], lines);
        Assert.Equal(0, failed);
    }

    // Scenario: LDAP-001/S-24 바이트 조각을 이어 줄로 나눈다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-24")]
    public void Feed_EmptyLine_IsSkippedWithoutFailure()
    {
        var (lines, failed) = Feed(Utf8("a\n\n"));

        Assert.Equal(["a"], lines);
        Assert.Equal(0, failed);
    }

    // Scenario: LDAP-001/S-24 바이트 조각을 이어 줄로 나눈다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-24")]
    public void Feed_LineOverFourMiB_DiscardsUntilNewlineAndCountsOneFailure()
    {
        var (lines, failed) = Feed(new byte[4194304], Utf8("x\n"), Utf8("b\n"));

        Assert.Equal(["b"], lines);
        Assert.Equal(1, failed);
    }

    // Scenario: LDAP-001/S-24 바이트 조각을 이어 줄로 나눈다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-24")]
    public void Disconnected_WithPartialLine_DropsTheRemainderWithoutFailure()
    {
        var splitter = new PipeLineSplitter();
        var first = splitter.Feed(Utf8("a"));

        splitter.Disconnected();
        var second = splitter.Feed(Utf8("b\n")).Select(line => Encoding.UTF8.GetString(line)).ToList();

        Assert.Empty(first);
        Assert.Equal(["b"], second);
        Assert.Equal(0, splitter.FailedCount);
    }
}
