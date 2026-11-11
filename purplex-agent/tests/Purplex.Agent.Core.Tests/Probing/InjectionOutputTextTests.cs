using System.Text;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>
/// <c>injection</c> 명령의 출력 글자(RPC-002 4.2·4.3절). 계약: <c>InjectionOutputText.Format(ScanResult)</c>는 LF 줄 끝의 글자를 돌려준다(UTF-8·BOM 없음으로 쓰는 것은 명령 몫).
/// 기대값은 제품 코드가 아니라 <c>contracts/rpc-injection/</c> 예시 파일에서 읽는다.
/// </summary>
public sealed class InjectionOutputTextTests
{
    private static readonly UTF8Encoding Utf8 = new(false);

    // Scenario: RPC-002/S-36 성공 조사의 출력이 예시 파일과 같다
    [Fact]
    [Trait("Scenario", "RPC-002/S-36")]
    public void Format_SuccessSample_MatchesExampleFileByteForByte()
    {
        var result = ReadSampleScan();

        var text = InjectionOutputText.Format(result);

        Assert.Equal(File.ReadAllBytes(ContractSamples.PathOf("rpc-injection/scan-success.txt")), Utf8.GetBytes(text));
    }

    // Scenario: RPC-002/S-37 분류가 0개이면 그 줄은 없다
    [Fact]
    [Trait("Scenario", "RPC-002/S-37")]
    public void Format_OnlyInjected_WritesOnlyTheSummaryLine()
    {
        var result = ProbeSamples.WithCounts(injected: 5, missing: 0, others: 0);

        var text = InjectionOutputText.Format(result);

        Assert.Equal("injection: injected=5 missing=0 protected=0 wow64=0 unreadable=0\n", text);
    }

    // Scenario: RPC-002/S-38 실패 조사의 출력은 한 줄이다
    [Fact]
    [Trait("Scenario", "RPC-002/S-38")]
    public void Format_Failure_MatchesExampleFileByteForByte()
    {
        var result = ScanResult.Failure("프로세스 목록을 읽지 못했습니다 (오류 5)");

        var text = InjectionOutputText.Format(result);

        Assert.Equal(File.ReadAllBytes(ContractSamples.PathOf("rpc-injection/scan-failure.txt")), Utf8.GetBytes(text));
    }

    // 입력 표(scan-success.tsv)의 줄을 순서대로 읽어 조사 결과로 만든다.
    private static ScanResult ReadSampleScan()
    {
        var path = ContractSamples.PathOf("rpc-injection/scan-success.tsv");
        var items = File.ReadAllLines(path, Utf8).Select(line => line.Split('\t')).Select(cells =>
            ProbeSamples.Item(Enum.Parse<ProcessClass>(cells[0], ignoreCase: true), long.Parse(cells[1], System.Globalization.CultureInfo.InvariantCulture), cells[2]));
        return ScanResult.Success(items);
    }
}
