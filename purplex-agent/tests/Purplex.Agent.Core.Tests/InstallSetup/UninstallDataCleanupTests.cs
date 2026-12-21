using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// 토큰 지우기와 데이터 정리(INS-003 BR-32~BR-35). 임시 폴더 시험은 실제 지우기 어댑터
/// <c>Infrastructure.InstallSetup.UninstallFileSystem</c>(<c>IUninstallFiles</c>)을 쓰고, 연결 지점·소유자 시험은 메모리 폴더 나무를 쓴다.
/// </summary>
public sealed class UninstallDataCleanupTests : IDisposable
{
    private static readonly string[] SampleFiles =
    [
        @"rules\ldap-rules.json", @"logs\a.log", @"sent-logs\b.log", @"ldap-queue\segment-00000001.wal",
        @"certs\client.crt", @"mycerts\collector-ca.crt", "install-setup.log", "uninstall-pending.flag",
    ];

    private readonly UninstallRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private void WriteSample()
    {
        foreach (var file in SampleFiles)
        {
            _rig.WriteData(file);
        }

        Directory.CreateDirectory(_rig.DataPath("emptycerts"));
    }

    private void WriteProtectedToken()
    {
        _rig.WriteData(".portal-token");
        File.SetAttributes(_rig.DataPath(".portal-token"), FileAttributes.Hidden | FileAttributes.ReadOnly);
    }

    // Scenario: INS-003/S-17 기본 데이터 정리는 인증서를 포함해 데이터 폴더를 통째로 지운다
    [Fact]
    [Trait("Scenario", "INS-003/S-17")]
    public async Task Cleanup_DeletingData_RemovesTheWholeDataFolder()
    {
        // Given
        WriteSample();
        _rig.Settings.Values["TLS_CERT_DIR"] = _rig.DataPath("mycerts");
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.False(Directory.Exists(_rig.Data));
        Assert.Equal(0, outcome.ExitCode);
        // 파일 8개와 폴더 7개(rules, logs, sent-logs, ldap-queue, certs, mycerts, emptycerts)다.
        Assert.Contains("완료: 데이터 정리 (지운 항목 15개)", outcome.Lines);
    }

    // Scenario: INS-002/S-53 다시 설치할 때는 예시 규칙과 인증서만 남기고 데이터를 지운다
    [Fact]
    [Trait("Scenario", "INS-002/S-53")]
    public void CleanData_RemovesEverythingButRuleSamples()
    {
        // Given
        WriteSample();
        _rig.WriteData(@"rules\samples\b3.json");
        _rig.Account.Sid = "S-1-5-18";
        // When
        var outcome = new Purplex.Agent.Core.Uninstall.CleanInstallRunner(_rig.Paths, _rig.Ports()).Run([]);
        // Then
        Assert.Equal(0, outcome.ExitCode);
        // 기대값 변경: MSI가 방금 놓은 certs 폴더의 인증서는 남긴다. 다른 폴더(mycerts)는 지운다.
        Assert.Equal(["certs", @"certs\client.crt", "clean-data.log", "rules", @"rules\samples", @"rules\samples\b3.json"], _rig.Remaining());
    }

    // Scenario: INS-003/S-18 KEEP_DATA=1이면 제거 표시 파일만 지우고 나머지를 남긴다
    [Fact]
    [Trait("Scenario", "INS-003/S-18")]
    public async Task Cleanup_KeepingData_DeletesOnlyTokenAndMarker()
    {
        // Given
        WriteSample();
        _rig.WriteData(".portal-token");
        // When
        var outcome = await _rig.CleanupAsync("1");
        // Then
        Assert.False(File.Exists(_rig.DataPath(".portal-token")));
        Assert.False(File.Exists(_rig.MarkerPath));
        Assert.All(SampleFiles.Where(file => file != "uninstall-pending.flag"), file => Assert.True(File.Exists(_rig.DataPath(file)), file));
        Assert.Contains("완료: 데이터 정리 (KEEP_DATA=1이라 제거 표시 파일만 지웁니다)", outcome.Lines);
    }

    // Scenario: INS-003/S-19 데이터 폴더와 안쪽 연결 지점은 따라가지 않는다
    [Theory]
    [Trait("Scenario", "INS-003/S-19")]
    [InlineData("없다", "완료: 데이터 정리 (데이터 폴더가 없습니다)")]
    [InlineData("연결 지점", "경고: 데이터 정리 (연결 지점입니다)")]
    [InlineData("소유자 Users", "경고: 데이터 정리 (소유자가 SYSTEM이나 Administrators가 아닙니다)")]
    public async Task Cleanup_UnusableDataFolder_DeletesNothingAndWritesNoLog(string state, string line)
    {
        // Given
        var tree = new MemoryDataTree();
        if (state != "없다")
        {
            var kind = state == "연결 지점" ? SetupFolderKind.ReparsePoint : SetupFolderKind.Directory;
            tree.Add(_rig.Data, kind, state == "소유자 Users" ? SetupOwner.Other : SetupOwner.Administrators);
            tree.Add(_rig.DataPath("keep.txt"), SetupFolderKind.File);
        }

        var files = new MemorySetupFiles();
        _rig.Security = tree;
        _rig.Entries = tree;
        _rig.SetupFiles = files;
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Contains(line, outcome.Lines);
        Assert.Empty(tree.Deleted);
        Assert.DoesNotContain(files.Files.Keys, path => path.EndsWith("uninstall.log", StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: INS-003/S-19 데이터 폴더와 안쪽 연결 지점은 따라가지 않는다
    [Fact]
    [Trait("Scenario", "INS-003/S-19")]
    public async Task Cleanup_JunctionInsideData_DeletesTheLinkWithoutFollowingIt()
    {
        // Given
        var tree = new MemoryDataTree();
        tree.Add(_rig.Data, SetupFolderKind.Directory);
        tree.Add(_rig.DataPath("a.txt"), SetupFolderKind.File);
        tree.Add(_rig.DataPath("logs"), SetupFolderKind.ReparsePoint);
        // 연결 지점 너머(다른 폴더 X)의 파일이다. 따라 들어가면 이 항목이 지워진다.
        tree.Add(_rig.DataPath(@"logs\in-target.txt"), SetupFolderKind.File);
        _rig.Security = tree;
        _rig.Entries = tree;
        _rig.SetupFiles = new MemorySetupFiles();
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Contains("완료: 데이터 정리 (지운 항목 2개)", outcome.Lines);
        Assert.False(tree.Contains(_rig.DataPath("logs")));
        Assert.True(tree.Contains(_rig.DataPath(@"logs\in-target.txt")));
    }

    // Scenario: INS-003/S-20 지우지 못한 항목은 상대 경로와 예외 형식으로 적고 계속한다
    [Fact]
    [Trait("Scenario", "INS-003/S-20")]
    public async Task Cleanup_OneFileCannotBeDeleted_ReportsItAndContinues()
    {
        // Given
        _rig.WriteData(@"logs\a.log");
        _rig.WriteData(@"rules\ldap-rules.json");
        File.SetAttributes(_rig.DataPath(@"rules\ldap-rules.json"), FileAttributes.ReadOnly | FileAttributes.Hidden);
        _rig.Entries = new FailingUninstallFiles(_rig.Entries, _rig.DataPath(@"logs\a.log"));
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        var lines = outcome.Lines.ToList();
        Assert.Contains(@"지우지 못함: logs\a.log (IOException)", lines);
        var summary = lines.IndexOf("경고: 데이터 정리 (지우지 못한 항목 1개)");
        Assert.True(summary >= 0);
        Assert.False(File.Exists(_rig.DataPath(@"rules\ldap-rules.json")));
        Assert.True(lines.FindIndex(line => line.Contains("설치 입력값 지우기", StringComparison.Ordinal)) > summary);
        Assert.True(lines.FindIndex(line => line.Contains("이벤트 로그 원본 지우기", StringComparison.Ordinal)) > summary);
    }

    // Scenario: INS-003/S-21 포털 토큰은 KEEP_DATA와 관계없이 지운다
    [Theory]
    [Trait("Scenario", "INS-003/S-21")]
    [InlineData(true, "1", "완료: 포털 토큰 지우기")]
    [InlineData(true, "0", "완료: 포털 토큰 지우기")]
    [InlineData(false, "0", "완료: 포털 토큰 지우기 (파일이 없습니다)")]
    public async Task Cleanup_PortalToken_IsAlwaysDeleted(bool exists, string keep, string line)
    {
        // Given
        if (exists)
        {
            WriteProtectedToken();
        }

        // When
        var outcome = await _rig.CleanupAsync(keep);
        // Then
        Assert.Contains(line, outcome.Lines);
        Assert.False(File.Exists(_rig.DataPath(".portal-token")));
    }
}
