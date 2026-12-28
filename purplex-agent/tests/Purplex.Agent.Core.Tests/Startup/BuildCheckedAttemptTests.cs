using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class BuildCheckedAttemptTests
{
    private const int LsassId = 1234;
    private static readonly TestPeLayout Disk = new() { TimeDateStamp = 0x11223344, ImageSize = 0x20000, CheckSum = 0x55667788 };

    private readonly FakeInjectionAttempt _inner = new();
    private readonly ListAgentLog _log = new();

    // Scenario: LDAP-002/S-82 빌드가 같을 때만 주입 시도로 넘어간다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-82")]
    [InlineData("같은 빌드", 1, "", 0)]
    [InlineData("만든 시각 표시만 다름", 0, "ntdsai 빌드 비교", 0)]
    [InlineData("이미지 크기만 다름", 0, "ntdsai 빌드 비교", 0)]
    [InlineData("검사 합만 다름", 0, "ntdsai 빌드 비교", 0)]
    [InlineData("접근 거부", 0, "ntdsai 빌드 읽기", 5)]
    [InlineData("아직 올라가지 않음", 0, "ntdsai 빌드 읽기", 126)]
    [InlineData("머리말이 깨짐", 0, "ntdsai 빌드 읽기", 193)]
    [InlineData("파일 쪽 정보가 없음", 0, "ntdsai 빌드 읽기", 0)]
    public void Run_ByLoadedBuild_InjectsOnlyWhenSame(string loaded, int innerCalls, string step, int code)
    {
        var offsets = ScriptedRules.Offsets();
        var known = loaded == "파일 쪽 정보가 없음" ? offsets : new HookOffsets(offsets.Values) { Build = new ImageBuild(0x11223344, 0x20000, 0x55667788) };
        var reader = new FixedHeader(HeaderOf(loaded));
        var attempt = new BuildCheckedAttempt(_inner, new NtdsaiBuildCheck(new FixedOffsets(known), reader, _log));

        var result = attempt.Run(new InjectionRequest(LsassId, @"C:\purplex-ldap.dll"));

        Assert.Equal(innerCalls, _inner.Calls);
        Assert.Equal(innerCalls == 1, result.Succeeded);
        Assert.Equal((step, code), (result.Step, result.ErrorCode));
        Assert.All(reader.ProcessIds, id => Assert.Equal(LsassId, id));
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-82")]
    public void Run_DifferentBuild_LogsBothBuildsAndRebootHint()
    {
        var known = new HookOffsets(ScriptedRules.Offsets().Values) { Build = new ImageBuild(0x11223344, 0x20000, 0x55667788) };
        var reader = new FixedHeader(HeaderOf("검사 합만 다름"));

        new BuildCheckedAttempt(_inner, new NtdsaiBuildCheck(new FixedOffsets(known), reader, _log))
            .Run(new InjectionRequest(LsassId, @"C:\purplex-ldap.dll"));

        Assert.Equal(
            "LSASS에 올라간 ntdsai.dll과 디스크의 ntdsai.dll이 다른 빌드입니다 "
            + "(LSASS 11223344-00020000-00000001, 디스크 11223344-00020000-55667788). 서버를 재부팅해야 합니다",
            Assert.Single(_log.Warnings));
    }

    // Scenario: LDAP-002/S-83 빌드 확인에 세 번 실패하면 사유를 남기고 표시를 되돌린다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-83")]
    [InlineData("ntdsai 빌드 비교", 0, "주입 실패 (단계 ntdsai 빌드 비교, 오류 0, 서버 재부팅 필요)")]
    [InlineData("ntdsai 빌드 읽기", 5, "주입 실패 (단계 ntdsai 빌드 읽기, 오류 5, RunAsPPL 확인 필요)")]
    [InlineData("ntdsai 빌드 읽기", 126, "주입 실패 (단계 ntdsai 빌드 읽기, 오류 126)")]
    public void InjectAsync_CheckFailsThreeTimes_SetsReasonAndRevertsMarker(string step, int code, string reason)
    {
        var marker = FakeCrashMarkerFile.WithValue(null);
        var rig = new PathRig(marker, _inner);
        var guarded = new BuildCheckedAttempt(_inner, new FakeBuildCheck { Failure = AttemptResult.Failure(step, code) });
        var path = new NewInjectionPath(new NewPathPorts(guarded, rig.Keeper, rig.Waiter), rig.Services);

        var injected = rig.Drive(path.InjectAsync(rig.Request, CancellationToken.None));

        Assert.False(injected);
        Assert.Equal(0, _inner.Calls);
        Assert.Equal(PathRig.InjectionPrefix + reason, rig.InjectionReason);
        Assert.NotEmpty(marker.Writes);
        Assert.Null(marker.Value);
    }

    private static LoadedImageHeader HeaderOf(string loaded)
    {
        var layout = loaded switch
        {
            "만든 시각 표시만 다름" => Disk with { TimeDateStamp = 1 },
            "이미지 크기만 다름" => Disk with { ImageSize = 0x30000 },
            "검사 합만 다름" => Disk with { CheckSum = 1 },
            _ => Disk,
        };
        return loaded switch
        {
            "접근 거부" => new LoadedImageHeader(null, 5),
            "아직 올라가지 않음" => new LoadedImageHeader(null, 126),
            "머리말이 깨짐" => new LoadedImageHeader(new byte[512], 0),
            _ => new LoadedImageHeader(TestPe.Build(OffsetCandidates.ExportsExcept([]), layout)[..512], 0),
        };
    }

    private sealed class FixedOffsets(HookOffsets offsets) : IHookOffsetsSource
    {
        public HookOffsets? Find() => offsets;
    }

    private sealed class FixedHeader(LoadedImageHeader header) : ILoadedImageReader
    {
        public List<int> ProcessIds { get; } = [];

        public LoadedImageHeader ReadHeader(int processId)
        {
            ProcessIds.Add(processId);
            return header;
        }
    }
}
