using Purplex.Agent.Core.Settings;
using System.Text;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>
/// 포털 계약 예시(contracts/portal-ws/)와 스펙 4.2절의 "예시 값"을 한 곳에 둔다. 에이전트가 쓰는 메시지는 예시 파일과 바이트까지 같아야 한다(BR-69).
/// Service.Tests도 링크해서 쓴다.
/// </summary>
public static class PortalSamples
{
    public const string TokenText = "tok-9f3a-SECRET";

    public static PortalIdentity Identity { get; } = new("DC01", "10.0.70.5", "2026-11-19T01:02:03Z");

    public static PortalCounts Counts(long failed = 0) => new(3, 120, 5400, 86000, failed);

    public static PortalReport Report(long failed, params string[] reasons) => new(reasons, Counts(failed), 2, AgentLogLevel.Information);

    /// <summary>예시 파일의 내용. 끝 줄바꿈은 지운다.</summary>
    public static string Fixture(string fileName) => ContractSamples.ReadText("portal-ws/" + fileName);

    public static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    public static string[] FixtureLines(string fileName) =>
        Fixture(fileName).Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
