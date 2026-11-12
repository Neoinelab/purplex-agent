using System.Globalization;
using System.Text.RegularExpressions;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>contracts/rpc-event/&lt;id&gt;.fields.tsv의 값과 읽은 이벤트를 견주는 시험 지원 코드. 표기 규칙은 contracts/README.md의 ldap-event와 같다.</summary>
internal static partial class RpcFieldTable
{
    public static void AssertMatches(RpcEventEntry entry, string id)
    {
        foreach (var row in Rows(id))
        {
            Assert.Equal(Unescape(row[1]), Render(entry, row[0]));
        }
    }

    /// <summary>예시의 ProcessID. 연결 PID가 줄과 같은 정상 연결을 흉내 낼 때 쓴다.</summary>
    public static uint ProcessIdOf(string id) =>
        uint.Parse(Rows(id).First(row => row[0] == "ProcessID")[1], CultureInfo.InvariantCulture);

    private static IEnumerable<string[]> Rows(string id) =>
        ContractSamples.ReadText($"rpc-event/{id}.fields.tsv").Split('\n').Select(row => row.Split('\t', 2));

    // fields.tsv 문자열은 역슬래시 두 개, \n, \t, \u00xx만 풀어 읽는다.
    private static string Unescape(string value) => EscapePattern().Replace(
        value,
        match => match.Groups[1].Value switch
        {
            "\\" => "\\",
            "n" => "\n",
            "t" => "\t",
            var code => ((char)int.Parse(code[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString(),
        });

    [GeneratedRegex(@"\\(\\|n|t|u[0-9a-fA-F]{4})")]
    private static partial Regex EscapePattern();

    private static string Render(RpcEventEntry entry, string key) => key switch
    {
        "Operation" => entry.Operation,
        "FunctionName" => entry.FunctionName,
        "ProcessID" => Number(entry.ProcessId),
        "ProcessName" => entry.ProcessName,
        "Protocol" => entry.Protocol,
        "Endpoint" => entry.Endpoint,
        "SourceAddress" => entry.SourceAddress,
        "UuidString" => entry.UuidString,
        "OpNum" => Number(entry.OpNum),
        "ClientName" => entry.ClientName,
        "AuthnLevel" => Number(entry.AuthnLevel),
        "AuthnSvc" => Number(entry.AuthnSvc),
        "SrcPort" => entry.SrcPort,
        "DestAddress" => entry.DestAddress,
        "DstPort" => entry.DstPort,
        "ClientSID" => entry.ClientSid,
        "User" => entry.User,
        "Action" => entry.Action,
        "MatchedRuleName" => entry.MatchedRuleName,
        "RulesetHash" => entry.RulesetHash,
        "DocumentHash" => entry.DocumentHash,
        "ConfigSequence" => Number(entry.ConfigSequence),
        "RuleCount" => Number(entry.RuleCount),
        "Reason" => entry.Reason,
        "ConnectionsDropped" => Number(entry.ConnectionsDropped),
        "EventsLost" => Number(entry.EventsLost),
        "OtherLost" => Number(entry.OtherLost),
        "DiagnosticsLost" => Number(entry.DiagnosticsLost),
        "FaultsCaught" => Number(entry.FaultsCaught),
        "NativeEventId" => Number(entry.NativeEventId),
        "Timestamp" => Number(entry.Timestamp),
        _ => throw new InvalidOperationException($"알 수 없는 키: {key}"),
    };

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
