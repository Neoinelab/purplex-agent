using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>INS-002 시험이 쓰는 기본 속성 묶음과 가짜 경로. Service.Tests도 링크해서 쓴다.</summary>
public static class SetupSamples
{
    public const string Token = "tok-INS002-abc";

    public static readonly string[] Names =
    [
        "SERVER_PORTAL_URL", "PROTECTION_MODE", "AGENT_PROFILE", "AGENT_ID", "USE_TLS",
        "GRPC_TLS", "TLS_CERT_DIR", "RUN_OFFSET_EXTRACTION", "PORTAL_TOKEN",
    ];

    /// <summary>메모리 위 가짜 파일에 쓰는 시험의 경로. 실제 폴더가 아니다.</summary>
    public static SetupPaths FakePaths { get; } = new()
    {
        ProgramDataDirectory = @"C:\Fake\ProgramData\PurpleXAgent",
        InstallDirectory = @"C:\Fake\Program Files\PurpleXAgent",
        SymbolCacheDirectory = @"C:\Fake\Symbols",
    };

    /// <summary>시나리오의 "기본 속성 묶음"이다.</summary>
    public static List<string> Defaults() =>
    [
        "SERVER_PORTAL_URL=", "PROTECTION_MODE=", "AGENT_PROFILE=Production", "AGENT_ID=", "USE_TLS=",
        "GRPC_TLS=", "TLS_CERT_DIR=", "RUN_OFFSET_EXTRACTION=0", "PORTAL_TOKEN=",
    ];

    /// <summary>기본 묶음에서 이름이 같은 인수를 <c>이름=값</c>으로 바꾼다.</summary>
    public static List<string> With(params string[] replacements)
    {
        var arguments = Defaults();
        foreach (var replacement in replacements)
        {
            var name = replacement[..replacement.IndexOf('=', StringComparison.Ordinal)];
            var index = arguments.FindIndex(argument => argument.StartsWith(name + "=", StringComparison.Ordinal));
            arguments[index] = replacement;
        }

        return arguments;
    }

    /// <summary>INS-003의 토큰 T다.</summary>
    public const string UpgradeToken = "tok-INS003-xyz";

    /// <summary>INS-003 시나리오의 "기본 속성 묶음"이다. 기본 묶음과 같되 <c>AGENT_PROFILE</c>이 비어 있다. 바꿀 인수를 줄 수 있다.</summary>
    public static List<string> NoProfile(params string[] replacements) => With(["AGENT_PROFILE=", .. replacements]);

    public static string DataPath(string relative) => Path.Combine(FakePaths.ProgramDataDirectory, relative);

    public static string InstallPath(string relative) => Path.Combine(FakePaths.InstallDirectory, relative);
}
