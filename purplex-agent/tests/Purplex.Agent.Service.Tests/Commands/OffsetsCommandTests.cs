using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Commands;

/// <summary>
/// offsets 명령(HEALTH-001 BR-38~BR-41, 4.4절). 실제 명령 실행 경로(AgentProgram)를 돌리고 ntdsai.dll 읽기(<c>INtdsaiFile</c>)와
/// 심볼(<c>ISymbolSource</c>)만 Fake로 바꾼다. 기대하는 조립: 명령 실행도 이 두 포트를 컨테이너에서 얻고, 시험의 등록이 뒤에서 덮는다.
/// </summary>
public sealed class OffsetsCommandTests : IDisposable
{
    private const string SystemPath = @"C:\Windows\System32\ntdsai.dll";
    private const string DefaultSymbolPath = @"srv*C:\Symbols*https://msdl.microsoft.com/download/symbols";

    // 4.4절 예의 위치. 끝의 두 키는 심볼로 찾는다(export 12개, 심볼 2개).
    private static readonly Dictionary<string, uint> ExportPositions = new(StringComparer.Ordinal)
    {
        ["addRequest"] = 358560,
        ["delRequest"] = 359120,
        ["modifyRequest"] = 360448,
        ["modifyDNRequest"] = 361904,
        ["compareRequest"] = 362816,
        ["searchRequest"] = 481272,
        ["extendedRequest"] = 492032,
        ["init"] = 300112,
        ["cleanup"] = 301520,
        ["setSecurityContextAtts"] = 305664,
        ["getUserNameA"] = 410880,
        ["getUserSIDFromCurrentToken"] = 411392,
    };

    private static readonly TestPeLayout WideLayout = new() { ImageSize = 0x100000, ExecutableStart = 0x40000, ExecutableEnd = 0x80000 };

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();
    private readonly FakeSymbols _symbols = new();

    public void Dispose() => _harness.Dispose();

    // Scenario: HEALTH-001/S-45 16개 키를 모두 찾으면 머리줄과 16줄을 쓰고 0으로 끝낸다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-45")]
    public async Task Offsets_AllKeysFound_PrintsExampleOutputAndExitsZero()
    {
        var file = new PathNtdsaiFile(SystemPath, Image(except: []));
        GivenSymbolsFor("impersonateAnyClient", "unImpersonateAnyClient");

        var exitCode = await Run(file, "offsets");

        Assert.Equal(0, exitCode);
        Assert.Equal(HealthSamples.FileLines("offsets-output.txt"), _harness.Captured.OutputLines);
        Assert.Empty(_harness.Captured.ErrorLines);
        Assert.Empty(Directory.GetFiles(_harness.Workspace.Root, "*", SearchOption.AllDirectories));
    }

    // Scenario: HEALTH-001/S-46 ntdsai.dll을 읽지 못하면 한 줄 오류를 쓰고 1로 끝낸다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-46")]
    public async Task Offsets_FileUnreadable_PrintsOneErrorLineAndExitsOne()
    {
        var file = new PathNtdsaiFile(SystemPath, null) { Failure = new FileNotFoundException("Could not find file") };

        var exitCode = await Run(file, "offsets");

        Assert.Equal(1, exitCode);
        Assert.Equal([$"offsets-error: ntdsai.dll을 읽지 못했습니다 ({SystemPath}): Could not find file"], _harness.Captured.OutputLines);
    }

    // Scenario: HEALTH-001/S-47 찾지 못한 키를 A.10 순서로 적고 1로 끝낸다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-47")]
    public async Task Offsets_InitAndCleanupMissing_PrintsMissingKeysInSpecOrderAndExitsOne()
    {
        var file = new PathNtdsaiFile(SystemPath, Image(except: ["cleanup", "init"]));
        GivenSymbolsFor("impersonateAnyClient", "unImpersonateAnyClient");

        var exitCode = await Run(file, "offsets");

        Assert.Equal(1, exitCode);
        Assert.Equal(["offsets-error: 함수 위치를 찾지 못했습니다: init, cleanup"], _harness.Captured.OutputLines);
    }

    // Scenario: HEALTH-001/S-48 심볼 경로는 인수를 글자 그대로 쓰고, 없으면 기본값을 쓴다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-48")]
    [InlineData("offsets", DefaultSymbolPath)]
    [InlineData(@"offsets srv*C:\Symbols", @"srv*C:\Symbols")]
    public async Task Offsets_SymbolPathArgument_IsPassedAsGiven(string commandLine, string expected)
    {
        var file = new PathNtdsaiFile(SystemPath, Image(except: []));
        GivenSymbolsFor("impersonateAnyClient", "unImpersonateAnyClient");

        await Run(file, commandLine.Split(' '));

        Assert.Equal([new SymbolSessionRequest(expected, SystemPath)], _symbols.Opened);
    }

    private static byte[] Image(string[] except)
    {
        var exports = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (var (key, position) in ExportPositions.Where(pair => !except.Contains(pair.Key)))
        {
            var name = key switch
            {
                "searchRequest" => OffsetCandidates.SearchWithLogging,
                "extendedRequest" => OffsetCandidates.ExtendedWithControls,
                _ => OffsetCandidates.ByKey[key][0],
            };
            exports[name] = position;
        }

        return TestPe.Build(exports, WideLayout);
    }

    private void GivenSymbolsFor(params string[] keys)
    {
        var positions = new Dictionary<string, uint>(StringComparer.Ordinal) { ["impersonateAnyClient"] = 412160, ["unImpersonateAnyClient"] = 412544 };
        foreach (var key in keys)
        {
            _symbols.Known[OffsetCandidates.ByKey[key][0]] = positions[key];
        }
    }

    private Task<int> Run(INtdsaiFile file, params string[] arguments) =>
        _harness.RunWithServicesAsync(
            services =>
            {
                services.AddSingleton(file);
                services.AddSingleton<ISymbolSource>(_symbols);
            },
            arguments);

    /// <summary>경로를 정할 수 있는 ntdsai.dll 읽기 Fake. 4.4절의 <c>file=</c>과 오류 줄이 실제 경로를 적는지 본다.</summary>
    private sealed class PathNtdsaiFile(string path, byte[]? bytes) : INtdsaiFile
    {
        public Exception? Failure { get; init; }

        public string Path => path;

        public byte[] ReadAllBytes() => Failure is { } failure ? throw failure : bytes!;
    }
}
