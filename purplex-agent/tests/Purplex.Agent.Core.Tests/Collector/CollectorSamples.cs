using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>필드 번호 표(field-numbers.tsv)의 한 줄. 예약 줄은 <see cref="Reserved"/>가 참이고 이름 자리에 예약한 번호나 이름이 있다.</summary>
public sealed record CollectorFieldRow(string Message, string Name, int Number, string Type, bool Repeated, bool Reserved, string ReservedValue);

/// <summary>값 예시(*.fields.tsv)의 한 줄. 값은 이미 풀어 읽은 글자다.</summary>
public sealed record CollectorExpectedValue(int Number, string Name, string Value);

/// <summary>
/// contracts/collector-grpc/ 예시를 읽고, contracts/ldap-event·rpc-event 줄을 실제 읽기·정규화로 바꾸는 시험 지원 코드(COLL-001 4.5절).
/// Communication.Tests·Integration.Tests도 링크해서 쓴다.
/// </summary>
public static partial class CollectorSamples
{
    public const string AgentId = "DC01";
    public const string AgentIp = "10.0.70.5";
    public const string UuidMarker = "<uuid-v4>";

    public static bool IsUuidV4(string text) => UuidPattern().IsMatch(text);

    /// <summary>contracts/ldap-event/&lt;id&gt;.jsonl 한 줄을 에이전트가 읽고 정규화한 이벤트.</summary>
    public static NormalizedEvent Ldap(string id) => EventNormalizer.Normalize(LdapEntry(id), AgentId);

    public static LdapEventEntry LdapEntry(string id)
    {
        var reader = new LdapEventLineReader(new ListAgentLog());
        Assert.True(reader.TryRead(Encoding.UTF8.GetBytes(ContractSamples.ReadText($"ldap-event/{id}.jsonl")), out var entry), $"ldap-event/{id}.jsonl을 읽지 못했습니다");
        return entry!;
    }

    /// <summary>contracts/rpc-event/&lt;id&gt;.jsonl 한 줄을 에이전트가 읽고 정규화한 이벤트.</summary>
    public static NormalizedEvent Rpc(string id) => EventNormalizer.Normalize(RpcEntry(id), AgentId);

    public static RpcEventEntry RpcEntry(string id)
    {
        var reader = new RpcEventLineReader(new ListAgentLog());
        Assert.True(reader.TryRead(Encoding.UTF8.GetBytes(ContractSamples.ReadText($"rpc-event/{id}.jsonl")), out var entry), $"rpc-event/{id}.jsonl을 읽지 못했습니다");
        return entry!;
    }

    public static NormalizedEvent Normalize(LdapEventEntry entry) => EventNormalizer.Normalize(entry, AgentId);

    public static NormalizedEvent Normalize(RpcEventEntry entry) => EventNormalizer.Normalize(entry, AgentId);

    /// <summary>contracts/collector-grpc/field-numbers.tsv 전체.</summary>
    public static IReadOnlyList<CollectorFieldRow> FieldNumbers() =>
        [.. Rows("collector-grpc/field-numbers.tsv").Select(ToFieldRow)];

    /// <summary>한 메시지의 필드 줄(예약 줄 제외).</summary>
    public static IReadOnlyList<CollectorFieldRow> FieldsOf(string message) =>
        [.. FieldNumbers().Where(row => row.Message == message && !row.Reserved)];

    /// <summary>contracts/collector-grpc/&lt;name&gt;.fields.tsv 전체.</summary>
    public static IReadOnlyList<CollectorExpectedValue> Expected(string name) =>
        [.. Rows($"collector-grpc/{name}.fields.tsv").Select(cells => new CollectorExpectedValue(
            int.Parse(cells[0], CultureInfo.InvariantCulture), cells[1], Unescape(cells[2])))];

    /// <summary>예시의 모든 줄을 <paramref name="render"/>(번호 → tsv 표기 글자)와 비교한다. &lt;uuid-v4&gt;는 형식만 본다.</summary>
    public static void AssertMatches(string name, Func<int, string> render)
    {
        foreach (var row in Expected(name))
        {
            var actual = render(row.Number);
            if (row.Value == UuidMarker)
            {
                Assert.True(IsUuidV4(actual), $"{name} {row.Number} {row.Name}: UUID 버전 4가 아님 '{actual}'");
            }
            else
            {
                Assert.True(row.Value == actual, $"{name} {row.Number} {row.Name}: 기대 '{row.Value}', 실제 '{actual}'");
            }
        }
    }

    /// <summary>문자열 값은 역슬래시 두 개, \n, \t, \u00xx만 풀어 읽는다(contracts/README.md). 앞에서부터 한 번에 풀어 겹침을 막는다.</summary>
    public static string Unescape(string value) => EscapePattern().Replace(
        value,
        match => match.Groups[1].Value switch
        {
            "\\" => "\\",
            "n" => "\n",
            "t" => "\t",
            var code => ((char)int.Parse(code[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString(),
        });

    private static IEnumerable<string[]> Rows(string path) =>
        ContractSamples.ReadText(path).Split('\n').Where(line => line.Length > 0).Select(line => line.Split('\t'));

    private static CollectorFieldRow ToFieldRow(string[] cells) => cells[1] == "reserved"
        ? new CollectorFieldRow(cells[0], "reserved", 0, string.Empty, false, true, cells[2])
        : new CollectorFieldRow(cells[0], cells[1], int.Parse(cells[2], CultureInfo.InvariantCulture), cells[3], cells[4] == "repeated", false, string.Empty);

    [GeneratedRegex("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$")]
    private static partial Regex UuidPattern();

    [GeneratedRegex(@"\\(\\|n|t|u[0-9a-fA-F]{4})")]
    private static partial Regex EscapePattern();
}
