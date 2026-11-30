using System.Text;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>임시 폴더의 실제 파일을 읽는 로그 폴더 부품(PORTAL-003 BR-19, BR-20). 임시 파일은 외부 시스템이 아니다.</summary>
public sealed class LogFolderReaderTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private LogFolderReader Reader() => new(_folder.PathOf("agent-.log"));

    public void Dispose() => _folder.Dispose();

    // Scenario: PORTAL-003/S-13 파일 끝에서 빈 줄을 뺀 줄을 순서대로 읽는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-13")]
    public void ReadTail_EmptyLinesAndCarriageReturns_AreDroppedAndOrderKept()
    {
        _folder.Write("agent-20261119.log", "a\r\nb\r\n\r\nc\r\nd\r\n");

        var three = Reader().ReadTail("agent-20261119.log", 3);
        var ten = Reader().ReadTail("agent-20261119.log", 10);

        Assert.Equal(["b", "c", "d"], three.Lines);
        Assert.Equal(["a", "b", "c", "d"], ten.Lines);
        Assert.Equal(new FileInfo(_folder.PathOf("agent-20261119.log")).Length, three.EndPosition);
    }

    // Scenario: PORTAL-003/S-13 파일 끝에서 빈 줄을 뺀 줄을 순서대로 읽는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-13")]
    public void ReadTail_FileIsOpenedByWriter_StillReads()
    {
        var path = _folder.Write("agent-20261119.log", "first\r\n");
        using var writer = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
        writer.Write(Encoding.UTF8.GetBytes("second\r\n"));
        writer.Flush();

        var tail = Reader().ReadTail("agent-20261119.log", 5);

        Assert.Equal(["first", "second"], tail.Lines);
    }

    // Scenario: PORTAL-003/S-13 파일 끝에서 빈 줄을 뺀 줄을 순서대로 읽는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-13")]
    public void ReadTail_InvalidUtf8Bytes_BecomeReplacementCharacter()
    {
        File.WriteAllBytes(_folder.PathOf("agent-20261119.log"), [(byte)'x', 0xFF, (byte)'y', 10]);

        var tail = Reader().ReadTail("agent-20261119.log", 1);

        Assert.Equal(["x�y"], tail.Lines);
    }

    // Scenario: PORTAL-003/S-15 압축 파일이 아닌 로그 파일 가운데 이름이 가장 큰 파일이 최근 파일이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-15")]
    public void RecentLogFile_SkipsCompressedAndNonLogNames_PicksGreatestName()
    {
        foreach (var name in new[] { "agent-20261118.log", "agent-20261119.log", "agent-20261120.log.gz", "agent-20261121.logx", "other.log" })
        {
            _folder.Write(name, "x\n");
        }

        var recent = Reader().RecentLogFile();

        Assert.Equal("agent-20261119.log", recent);
    }

    // Scenario: PORTAL-003/S-15 압축 파일이 아닌 로그 파일 가운데 이름이 가장 큰 파일이 최근 파일이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-15")]
    public void RecentLogFile_NamesDifferOnlyByCase_ComparesIgnoringCase()
    {
        _folder.Write("agent-20261118.log", "x\n");
        _folder.Write("AGENT-20261119.LOG", "x\n");

        var recent = Reader().RecentLogFile();

        Assert.Equal("AGENT-20261119.LOG", recent);
    }
}
