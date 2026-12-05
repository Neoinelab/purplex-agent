using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// uninstall 인수 해석, KEEP_DATA 해석, "제거 중" 판단(INS-003 BR-7·BR-11·BR-17). 기대하는 계약:
/// <c>UninstallArgumentParser.Parse(arguments)</c>(명령 이름 uninstall은 뺀 인수), <c>KeepDataValue.Read(value)</c>,
/// <c>UninstallMarkerState(paths, security) : IUninstallState</c>.
/// </summary>
public sealed class UninstallCommandTests
{
    private const string UsageLine = "사용 오류: uninstall 인수가 올바르지 않습니다";

    private static string[] Split(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // Scenario: INS-003/S-10 인수 모양이 틀리면 사용 오류다
    [Theory]
    [Trait("Scenario", "INS-003/S-10")]
    [InlineData("prepare", UninstallAction.Prepare, "")]
    [InlineData("cancel", UninstallAction.Cancel, "")]
    [InlineData("cleanup KEEP_DATA=", UninstallAction.Cleanup, "")]
    [InlineData("cleanup KEEP_DATA=a=b", UninstallAction.Cleanup, "a=b")]
    public void Parse_AgreedShapes_YieldActionAndKeepDataValue(string text, UninstallAction action, string keepData)
    {
        // Given
        var arguments = Split(text);
        // When
        var parsed = UninstallArgumentParser.Parse(arguments);
        // Then
        Assert.Null(parsed.UsageLine);
        Assert.Equal(action, parsed.Request!.Action);
        Assert.Equal(keepData, parsed.Request.KeepData);
    }

    // Scenario: INS-003/S-10 인수 모양이 틀리면 사용 오류다
    [Theory]
    [Trait("Scenario", "INS-003/S-10")]
    [InlineData("")]
    [InlineData("Prepare")]
    [InlineData("prepare extra")]
    [InlineData("cleanup")]
    [InlineData("cleanup KEEP=1")]
    [InlineData("cleanup KEEP_DATA=1 KEEP_DATA=0")]
    public async Task Run_WrongShape_WritesUsageErrorAndTouchesNothing(string text)
    {
        // Given
        using var rig = new UninstallRig();
        rig.WriteData(".portal-token");
        // When
        var outcome = await rig.RunAsync(Split(text));
        // Then
        Assert.Equal([UsageLine], outcome.ErrorLines);
        Assert.Equal(2, outcome.ExitCode);
        Assert.Empty(outcome.Lines);
        Assert.Equal([".portal-token"], rig.Remaining());
        Assert.Equal(0, rig.Filters.RemoveAllCalls);
        Assert.Equal(0, rig.Unload.Raised);
    }

    // Scenario: INS-003/S-11 KEEP_DATA 값은 지움과 남김으로 읽고 모르는 값은 남김이다
    [Theory]
    [Trait("Scenario", "INS-003/S-11")]
    [InlineData("", false, null)]
    [InlineData("0", false, null)]
    [InlineData("1", true, null)]
    [InlineData("yes", true, "경고: KEEP_DATA (값 'yes'을(를) 알 수 없어 데이터를 남깁니다)")]
    public void Read_KeepDataValue_MeansDeleteOrKeep(string value, bool keeps, string? warning)
    {
        // Given
        // When
        var reading = KeepDataValue.Read(value);
        // Then
        Assert.Equal(keeps, reading.KeepsData);
        Assert.Equal(warning, reading.WarningLine);
    }

    // Scenario: INS-003/S-24 제거 표시는 보통 파일일 때만 "제거 중"이다
    [Theory]
    [Trait("Scenario", "INS-003/S-24")]
    [InlineData("0바이트 보통 파일", true)]
    [InlineData("내용이 있는 보통 파일", true)]
    [InlineData("없다", false)]
    [InlineData("같은 이름의 폴더", false)]
    [InlineData("연결 지점", false)]
    [InlineData("확인할 때 IOException", false)]
    public void IsUninstalling_MarkerState_IsTrueOnlyForOrdinaryFile(string state, bool expected)
    {
        // Given
        using var folder = new TempFolder();
        var paths = new SetupPaths { ProgramDataDirectory = folder.Root, InstallDirectory = folder.Root, SymbolCacheDirectory = folder.Root };
        var marker = folder.PathOf("uninstall-pending.flag");
        var security = new FakeSetupSecurity { RealFolders = true };
        switch (state)
        {
            case "0바이트 보통 파일":
                folder.Write("uninstall-pending.flag", string.Empty);
                break;
            case "내용이 있는 보통 파일":
                folder.Write("uninstall-pending.flag", "x");
                break;
            case "같은 이름의 폴더":
                folder.CreateDirectory("uninstall-pending.flag");
                break;
            case "연결 지점":
                security.SetState(marker, SetupFolderKind.ReparsePoint);
                break;
        }

        ISetupSecurity port = state == "확인할 때 IOException" ? new UnreadableSecurity() : security;
        // When
        var result = new UninstallMarkerState(paths, port).IsUninstalling;
        // Then
        Assert.Equal(expected, result);
    }

    private sealed class UnreadableSecurity : ISetupSecurity
    {
        public SetupFolderState Inspect(string path) => throw new IOException("읽을 수 없습니다");

        public void Apply(SetupAclRequest request) => throw new NotSupportedException();
    }
}
