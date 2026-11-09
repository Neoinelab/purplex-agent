using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Offsets;

/// <summary>
/// 함수 위치 계산 계약: <c>new FunctionOffsetCalculator(INtdsaiFile file, ISymbolSource symbols, IAgentLog log).Calculate(string symbolSearchPath)</c>가
/// 16개 값(<see cref="HookOffsets"/>) 또는 null을 돌려준다. 시간 제한(BR-18)은 심볼 포트 앞의 다른 타입이 맡으므로 이 생성자에 시계가 없다.
/// </summary>
public sealed class FunctionOffsetCalculatorTests
{
    private const string SearchPath = @"srv*C:\Symbols*https://msdl.microsoft.com/download/symbols";

    private readonly ListAgentLog _log = new();
    private readonly FakeSymbols _symbols = new();

    private HookOffsets? Calculate(byte[] image) =>
        new FunctionOffsetCalculator(FakeNtdsaiFile.Containing(image), _symbols, _log).Calculate(SearchPath);

    private static Dictionary<string, uint> Expected(HookOffsets offsets) =>
        OffsetCandidates.AllKeys.Zip(offsets.Values).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);

    // Scenario: LDAP-002/S-05 모든 함수가 export에 있으면 심볼을 쓰지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-05")]
    public void Calculate_AllKeysInExports_Returns16ValuesWithoutOpeningSymbolSession()
    {
        var image = TestPe.Build(OffsetCandidates.ExportsExcept([]));

        var offsets = Calculate(image);

        Assert.NotNull(offsets);
        Assert.Equal(16, offsets.Values.Count);
        Assert.Equal(OffsetCandidates.PositionOf("addRequest"), Expected(offsets)["addRequest"]);
        Assert.Equal(OffsetCandidates.PositionOf("unImpersonateAnyClient"), Expected(offsets)["unImpersonateAnyClient"]);
        Assert.Empty(_symbols.Opened);
    }

    // Scenario: LDAP-002/S-06 export에 없는 키만 심볼로 찾는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-06")]
    public void Calculate_OnlyAddRequestMissing_AsksSymbolsForAddRequestCandidatesOnly()
    {
        var addCandidates = OffsetCandidates.ByKey["addRequest"];
        _symbols.Known[addCandidates[0]] = OffsetCandidates.PositionOf("addRequest");
        var image = TestPe.Build(OffsetCandidates.ExportsExcept(["addRequest"]));

        var offsets = Calculate(image);

        Assert.NotNull(offsets);
        Assert.Equal(16, offsets.Values.Count);
        Assert.Equal(OffsetCandidates.PositionOf("addRequest"), Expected(offsets)["addRequest"]);
        Assert.Equal(addCandidates, _symbols.Requested);
        Assert.Contains(_log.Infos, line => line.Contains("export 13개, 심볼 1개", StringComparison.Ordinal));
    }

    // Scenario: LDAP-002/S-07 키가 하나라도 빠지면 함수 위치를 돌려주지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-07")]
    [InlineData("init", "함수 위치를 찾지 못했습니다: init")]
    [InlineData("addRequest, searchRequest", "함수 위치를 찾지 못했습니다: addRequest, searchRequest, searchRequestVersion")]
    public void Calculate_AnyKeyMissing_ReturnsNullAndLogsMissingKeysInOrder(string missing, string expectedLog)
    {
        var keys = missing.Split(", ");
        var image = TestPe.Build(OffsetCandidates.ExportsExcept(keys));

        var offsets = Calculate(image);

        Assert.Null(offsets);
        Assert.Equal([expectedLog], _log.Errors);
    }

    // Scenario: LDAP-002/S-08 찾은 후보로 버전 표시를 정한다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-08")]
    [InlineData("searchRequest", OffsetCandidates.SearchWithoutLogging, "searchRequestVersion", 1u)]
    [InlineData("searchRequest", OffsetCandidates.SearchWithLogging, "searchRequestVersion", 2u)]
    [InlineData("extendedRequest", OffsetCandidates.ExtendedWithControls, "extendedRequestVersion", 5u)]
    [InlineData("extendedRequest", OffsetCandidates.ExtendedWithoutControls, "extendedRequestVersion", 4u)]
    public void Calculate_OnlyOneCandidateFound_SetsVersionFromThatCandidate(string key, string candidate, string versionKey, uint version)
    {
        var image = TestPe.Build(OffsetCandidates.ExportsExcept([], candidate));
        Assert.Contains(candidate, OffsetCandidates.ByKey[key]);

        var offsets = Calculate(image);

        Assert.NotNull(offsets);
        Assert.Equal(version, Expected(offsets)[versionKey]);
        Assert.Equal(OffsetCandidates.PositionOf(key), Expected(offsets)[key]);
    }

    // Scenario: LDAP-002/S-13 ntdsai.dll을 읽지 못하면 함수 위치를 돌려주지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-13")]
    [InlineData("파일 없음")]
    [InlineData("접근 거부")]
    public void Calculate_FileUnreadable_ReturnsNullAndLogsReadFailureThenAll16Keys(string failure)
    {
        Exception exception = failure == "파일 없음"
            ? new FileNotFoundException("파일 없음 흉내")
            : new UnauthorizedAccessException("접근 거부 흉내");
        var file = FakeNtdsaiFile.Failing(exception);
        var calculator = new FunctionOffsetCalculator(file, _symbols, _log);

        var offsets = calculator.Calculate(SearchPath);

        Assert.Null(offsets);
        Assert.Equal($"ntdsai.dll을 읽지 못했습니다 ({file.Path}): {exception.Message}", _log.Errors[0]);
        Assert.Equal("함수 위치를 찾지 못했습니다: " + string.Join(", ", OffsetCandidates.AllKeys), _log.Errors[1]);
    }
}
