using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// 인증서 폴더가 어디인지 안전하게 가릴 수 없을 때 데이터 정리가 아무것도 지우지 않는지 본다(INS-003 BR-33·BR-35).
/// 지운 고객 인증서는 되돌릴 수 없으므로 임시 폴더에 남은 항목을 직접 비교한다.
/// </summary>
public sealed class UninstallCertificateGuardTests : IDisposable
{
    private const string CoversDataLine = "경고: 데이터 정리 (TLS_CERT_DIR이 데이터 폴더이거나 그 상위 폴더라 건너뜁니다)";
    private const string ShortNameLine = "경고: 데이터 정리 (TLS_CERT_DIR에 짧은 이름 표기 ~가 있어 건너뜁니다)";

    private static readonly string[] SampleFiles =
    [
        "client.crt", "client.key", @"rules\ldap-rules.json", @"logs\a.log", @"certs\server.crt",
        @"mycerts\collector-ca.crt", "install-setup.log", "uninstall-pending.flag",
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
        _rig.WriteData(".portal-token");
    }

    // 정리 전 항목에서 토큰만 빠지고 제거 기록이 더해진 목록이다.
    private List<string> ExpectedWhenNothingIsSwept() => _rig.Remaining()
        .Where(path => path != ".portal-token")
        .Append("uninstall.log")
        .Order(StringComparer.Ordinal)
        .ToList();

    private string CertificateValue(string shape)
    {
        var data = _rig.Data;
        var parent = Path.GetDirectoryName(data)!;
        return shape switch
        {
            "데이터 폴더" => data,
            "끝에 역슬래시" => data + @"\",
            "대문자" => data.ToUpperInvariant(),
            "점 하나" => data + @"\.",
            "점 둘" => data + @"\mycerts\..",
            "상위 폴더" => parent,
            "상위 폴더와 끝 역슬래시" => parent + @"\",
            "점 둘로 쓴 상위 폴더" => data + @"\..",
            "드라이브 루트" => Path.GetPathRoot(data)!,
            "짧은 이름의 데이터 폴더" => Path.Combine(parent, "DATA~1"),
            "짧은 이름을 거친 안쪽 폴더" => Path.Combine(parent, "DATA~1", "mycerts"),
            "짧은 이름의 안쪽 폴더" => Path.Combine(data, "MYCERT~1"),
            "형제 폴더(이름 앞부분이 같음)" => Path.Combine(parent, "dat"),
            "형제 폴더(데이터 폴더 이름으로 시작)" => data + "-certs",
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "정하지 않은 모양입니다"),
        };
    }

    // Scenario: INS-003/S-17 기본 데이터 정리는 파일이 든 인증서 폴더와 제거 기록만 남긴다
    [Theory]
    [Trait("Scenario", "INS-003/S-17")]
    [InlineData("데이터 폴더", CoversDataLine)]
    [InlineData("끝에 역슬래시", CoversDataLine)]
    [InlineData("대문자", CoversDataLine)]
    [InlineData("점 하나", CoversDataLine)]
    [InlineData("점 둘", CoversDataLine)]
    [InlineData("상위 폴더", CoversDataLine)]
    [InlineData("상위 폴더와 끝 역슬래시", CoversDataLine)]
    [InlineData("점 둘로 쓴 상위 폴더", CoversDataLine)]
    [InlineData("드라이브 루트", CoversDataLine)]
    [InlineData("짧은 이름의 데이터 폴더", ShortNameLine)]
    [InlineData("짧은 이름을 거친 안쪽 폴더", ShortNameLine)]
    [InlineData("짧은 이름의 안쪽 폴더", ShortNameLine)]
    public async Task Cleanup_CertificateFolderCannotBeSeparatedFromData_DeletesNothingInData(string shape, string line)
    {
        // Given
        WriteSample();
        var expected = ExpectedWhenNothingIsSwept();
        _rig.Settings.Values["TLS_CERT_DIR"] = CertificateValue(shape);
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Equal(expected, _rig.Remaining());
        Assert.Equal([line], outcome.Lines.Where(text => text.Contains("데이터 정리", StringComparison.Ordinal)));
        Assert.Equal(1, outcome.ExitCode);
        Assert.Equal("종료 코드 1", outcome.Lines[^1]);
        Assert.Equal(outcome.Lines, File.ReadAllLines(_rig.LogPath));
        // 데이터 정리만 건너뛰고 다른 단계는 그대로 한다.
        Assert.Contains("완료: 포털 토큰 지우기", outcome.Lines);
        Assert.Contains("완료: 설치 입력값 지우기", outcome.Lines);
        Assert.Contains("완료: 이벤트 로그 원본 지우기", outcome.Lines);
        Assert.False(_rig.Settings.KeyExists);
        Assert.False(_rig.EventSources.Exists);
    }

    // Scenario: INS-003/S-17 기본 데이터 정리는 파일이 든 인증서 폴더와 제거 기록만 남긴다
    [Theory]
    [Trait("Scenario", "INS-003/S-17")]
    [InlineData("형제 폴더(이름 앞부분이 같음)")]
    [InlineData("형제 폴더(데이터 폴더 이름으로 시작)")]
    public async Task Cleanup_CertificateFolderBesideData_StillCleansData(string shape)
    {
        // Given
        WriteSample();
        _rig.Settings.Values["TLS_CERT_DIR"] = CertificateValue(shape);
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Equal(["certs", @"certs\server.crt", "uninstall.log"], _rig.Remaining());
        Assert.Equal(0, outcome.ExitCode);
    }

    // Scenario: INS-003/S-18 KEEP_DATA=1이면 제거 표시 파일만 지우고 나머지를 남긴다
    [Fact]
    [Trait("Scenario", "INS-003/S-18")]
    public async Task Cleanup_KeepingDataWithDataFolderAsCertificateFolder_StillDeletesTheMarker()
    {
        // Given
        WriteSample();
        _rig.Settings.Values["TLS_CERT_DIR"] = _rig.Data;
        // When
        var outcome = await _rig.CleanupAsync("1");
        // Then
        Assert.False(File.Exists(_rig.MarkerPath));
        Assert.Contains("완료: 데이터 정리 (KEEP_DATA=1이라 제거 표시 파일만 지웁니다)", outcome.Lines);
    }

    // Scenario: INS-003/S-17 기본 데이터 정리는 파일이 든 인증서 폴더와 제거 기록만 남긴다
    [Theory]
    [Trait("Scenario", "INS-003/S-17")]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public async Task Cleanup_CertificateFolderSettingCannotBeRead_DeletesNothingInData(Type failure)
    {
        // Given
        WriteSample();
        var expected = ExpectedWhenNothingIsSwept();
        _rig.Settings.Values["TLS_CERT_DIR"] = _rig.DataPath("mycerts");
        _rig.Settings.ReadFailure = (Exception)Activator.CreateInstance(failure)!;
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Equal(expected, _rig.Remaining());
        Assert.Equal([$"경고: 데이터 정리 ({failure.Name})"], outcome.Lines.Where(text => text.Contains("데이터 정리", StringComparison.Ordinal)));
        Assert.Equal(1, outcome.ExitCode);
        Assert.Equal(outcome.Lines, File.ReadAllLines(_rig.LogPath));
        Assert.Contains("완료: 포털 토큰 지우기", outcome.Lines);
        Assert.Contains("완료: 설치 입력값 지우기", outcome.Lines);
        Assert.Contains("완료: 이벤트 로그 원본 지우기", outcome.Lines);
        Assert.False(_rig.Settings.KeyExists);
        Assert.False(_rig.EventSources.Exists);
    }
}
